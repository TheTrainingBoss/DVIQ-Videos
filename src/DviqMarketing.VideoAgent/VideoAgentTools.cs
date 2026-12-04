using System.ComponentModel;
using System.Text;
using System.Text.Json;
using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using Microsoft.Extensions.AI;

namespace DviqMarketing.VideoAgent;

public sealed record VideoResult(string VideoPath, string CaptionPath, double DurationSeconds, Storyboard Storyboard);

/// <summary>
/// The tools the agent can call for one video job. The LLM makes the creative decisions; these tools read the
/// database and do the deterministic work (text-to-speech, timing, FFmpeg rendering) and report problems back
/// so the agent can correct its storyboard.
/// </summary>
public sealed class VideoAgentTools(
    AppSettings settings,
    VehicleRepository repository,
    SpeechService speech,
    string jobStockNumber,
    IReadOnlyDictionary<long, string> imageFiles,
    string workDir,
    string outputDir)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private int _attempts;

    public VideoResult? Result { get; private set; }

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(GetVehicleDetailsAsync, "get_vehicle_details"),
        AIFunctionFactory.Create(ListVehicleImagesAsync, "list_vehicle_images"),
        AIFunctionFactory.Create(GetDealerProfile, "get_dealer_profile"),
        AIFunctionFactory.Create(CreateMarketingVideoAsync, "create_marketing_video"),
    ];

    [Description("Returns the inventory record for a vehicle (year, make, model, trim, colors, mileage, price, engine, features...) as JSON.")]
    public async Task<string> GetVehicleDetailsAsync(
        [Description("Dealer stock number, e.g. DV-1001.")] string stockNumber,
        CancellationToken ct = default)
    {
        Log($"get_vehicle_details({stockNumber})");
        Vehicle? v = await repository.GetVehicleAsync(stockNumber, ct);
        return v is null
            ? Error($"No vehicle with stock number '{stockNumber}'.")
            : JsonSerializer.Serialize(new
            {
                v.StockNumber, v.Vin, Year = v.ModelYear, v.Make, v.Model, v.Trim, v.BodyStyle, v.ExteriorColor,
                v.InteriorColor, v.Mileage, Price = v.PriceText, v.Drivetrain, v.Engine, v.Transmission, v.FuelType,
                v.Features, v.Condition, v.Status,
            }, Json);
    }

    [Description("Lists the photos stored for a vehicle: image_id, shot_type (front_3q, side, rear_3q, interior) and size.")]
    public async Task<string> ListVehicleImagesAsync(
        [Description("Dealer stock number, e.g. DV-1001.")] string stockNumber,
        CancellationToken ct = default)
    {
        Log($"list_vehicle_images({stockNumber})");
        IReadOnlyList<VehicleImage> images = await repository.GetImagesAsync(stockNumber, includeData: false, ct);
        return images.Count == 0
            ? Error($"No photos found for '{stockNumber}'. Run the seeder first.")
            : JsonSerializer.Serialize(images.Select(i => new
            {
                image_id = i.ImageId, shot_type = i.ShotType, width = i.Width, height = i.Height, source = i.Source,
            }), Json);
    }

    [Description("Returns the dealership name, phone, website, city and tagline used on the end card and in the voiceover.")]
    public string GetDealerProfile()
    {
        Log("get_dealer_profile()");
        DealerSettings d = settings.Dealer;
        return JsonSerializer.Serialize(new { d.Name, d.Phone, d.Website, d.City, d.Tagline }, Json);
    }

    [Description("Generates the voiceover and renders the final 1080x1920 MP4 from the storyboard. Returns status ok with the file path, or status error with the problems to fix.")]
    public async Task<string> CreateMarketingVideoAsync(
        [Description("Dealer stock number of the vehicle in the video.")] string stockNumber,
        [Description("The complete storyboard for the video.")] Storyboard storyboard,
        CancellationToken ct = default)
    {
        _attempts++;
        Log($"create_marketing_video({stockNumber}) attempt {_attempts}: {storyboard.Scenes.Count} scenes, hook \"{storyboard.Hook}\"");

        if (!string.Equals(stockNumber.Trim(), jobStockNumber, StringComparison.OrdinalIgnoreCase))
        {
            return Error($"This job is for stock number {jobStockNumber}.");
        }
        Vehicle vehicle = await repository.GetVehicleAsync(stockNumber, ct)
            ?? throw new InvalidOperationException($"Vehicle {stockNumber} disappeared.");

        // ---- Validate the creative choices -------------------------------------------------------
        var problems = new List<string>();
        if (storyboard.Scenes.Count is < 3 or > 5) problems.Add("Use 3 or 4 scenes.");
        foreach (StoryboardScene s in storyboard.Scenes)
        {
            if (!imageFiles.ContainsKey(s.ImageId)) problems.Add($"image_id {s.ImageId} does not belong to this vehicle.");
            if (!VideoRenderer.Motions.Contains(s.Motion?.Trim().ToLowerInvariant() ?? "")) problems.Add($"Unknown motion '{s.Motion}'.");
            if (TextLayout.Sanitize(s.Caption).Length > 48) problems.Add($"Caption too long ({s.Caption.Length} chars, max 40): \"{s.Caption}\".");
        }
        if (string.IsNullOrWhiteSpace(storyboard.Hook) || WordCount(storyboard.Hook) > 7) problems.Add("Hook must be 1 to 6 words.");
        if (string.IsNullOrWhiteSpace(storyboard.CallToAction) || storyboard.CallToAction.Length > 36) problems.Add("Call to action must be 1 to 30 characters.");
        int words = WordCount(storyboard.VoiceoverScript);
        if (words is < 15 or > 55) problems.Add($"Voiceover has {words} words; write 30 to 42 words.");
        if (problems.Count > 0) return Error(problems);

        // ---- Voiceover ---------------------------------------------------------------------------
        double voiceSeconds = 0;
        string? voiceFile = null;
        if (speech.IsConfigured)
        {
            string voicePath = Path.Combine(workDir, "voiceover.mp3");
            await speech.SynthesizeAsync(storyboard.VoiceoverScript, voicePath, ct);
            voiceSeconds = await Ffmpeg.ProbeDurationAsync(voicePath, ct);
            Log($"  voiceover {voiceSeconds:0.0}s ({words} words)");
            if (voiceSeconds > 18.5)
            {
                int targetWords = (int)Math.Floor(words * 17.0 / voiceSeconds);
                return Error($"The voiceover runs {voiceSeconds:0.0} seconds, too long for a 20 second video. Shorten it to about {targetWords} words.");
            }
            voiceFile = "voiceover.mp3";
        }
        else
        {
            Log("  no speech deployment configured: rendering without voiceover");
        }

        // ---- Timing: keep the agent's proportions, fit 15-20 s and cover the voiceover -------------
        double endCard = settings.Video.EndCardSeconds;
        double[] durations = storyboard.Scenes.Select(s => Math.Clamp(s.DurationSeconds, 2.5, 6.0)).ToArray();
        double planned = VideoRenderer.TotalDuration(durations, endCard);
        double needed = voiceSeconds > 0 ? settings.Video.VoiceDelaySeconds + voiceSeconds + 1.2 : 0;
        double target = Math.Clamp(Math.Max(planned, needed), 15.0, 20.0);
        double scale = (target - endCard + durations.Length * VideoRenderer.Transition) / durations.Sum();
        durations = durations.Select(d => Math.Round(d * scale, 2)).ToArray();

        // ---- Render ------------------------------------------------------------------------------
        string? music = PickMusic();
        string fileStem = $"{vehicle.StockNumber}_{vehicle.ModelYear}_{Slug(vehicle.Make)}_{Slug(vehicle.Model)}_9x16";
        string videoPath = Path.Combine(outputDir, fileStem + ".mp4");
        if (music is not null) File.Copy(music, Path.Combine(workDir, "music" + Path.GetExtension(music)), overwrite: true);

        var request = new RenderRequest
        {
            WorkDir = workDir,
            Scenes = storyboard.Scenes.Select((s, i) =>
                new RenderScene(imageFiles[s.ImageId], durations[i], s.Motion.Trim().ToLowerInvariant(), s.Caption)).ToList(),
            Vehicle = vehicle,
            Dealer = settings.Dealer,
            Hook = storyboard.Hook,
            CallToAction = storyboard.CallToAction,
            OutputFile = videoPath,
            VoiceFile = voiceFile,
            MusicFile = music is null ? null : "music" + Path.GetExtension(music),
            MusicVolume = settings.Video.MusicVolume,
            VoiceDelaySeconds = settings.Video.VoiceDelaySeconds,
            EndCardSeconds = endCard,
        };

        double total;
        try
        {
            Log($"  rendering {target:0.0}s video{(music is null ? "" : $" with music '{Path.GetFileName(music)}'")}...");
            total = await VideoRenderer.RenderAsync(request, ct);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("ffmpeg failed", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(ex.Message);
            return Error("Rendering failed for a technical reason (see console). Try once more with simpler captions.");
        }

        // ---- Deliverables next to the video ------------------------------------------------------
        if (voiceFile is not null) File.Copy(Path.Combine(workDir, voiceFile), Path.Combine(outputDir, fileStem + "_voiceover.mp3"), overwrite: true);
        string captionPath = Path.Combine(outputDir, fileStem + "_caption.txt");
        string hashtags = string.Join(' ', storyboard.Hashtags.Select(h => "#" + h.Trim().TrimStart('#').Replace(" ", "")));
        // Licensed tracks (e.g. CC BY) need a credit in the post description: take it from CREDITS.txt.
        string? musicCredit = music is null
            ? null
            : MusicCredits.Find(Path.GetDirectoryName(music)!, Path.GetFileName(music));
        if (music is not null && musicCredit is null)
        {
            Log($"  WARNING: no credit for '{Path.GetFileName(music)}' in {MusicCredits.FileName}; add one if the license requires attribution");
        }

        string caption = $"{storyboard.SocialCaption.Trim()}\n\n{hashtags}\n";
        if (musicCredit is not null) caption += $"\n{musicCredit}\n";
        await File.WriteAllTextAsync(captionPath, caption, Encoding.UTF8, ct);
        await File.WriteAllTextAsync(Path.Combine(outputDir, fileStem + "_storyboard.json"), JsonSerializer.Serialize(new
        {
            vehicle.StockNumber, Rendered = DateTimeOffset.Now, DurationSeconds = Math.Round(total, 2),
            SceneDurations = durations, Music = music is null ? null : Path.GetFileName(music), MusicCredit = musicCredit,
            Storyboard = storyboard,
        }, Json), ct);

        Result = new VideoResult(videoPath, captionPath, total, storyboard);
        Log($"  saved {videoPath}");
        return JsonSerializer.Serialize(new
        {
            status = "ok", video_file = videoPath, duration_seconds = Math.Round(total, 1),
            voiceover_seconds = Math.Round(voiceSeconds, 1), scene_durations = durations,
            music = music is null ? "none" : Path.GetFileName(music),
        });
    }

    private string? PickMusic()
    {
        string folder = RepoPaths.Resolve(settings.Video.MusicFolder);
        if (!Directory.Exists(folder)) return null;
        string[] tracks = Directory.GetFiles(folder)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".m4a" or ".wav" or ".aac" or ".ogg")
            .ToArray();
        return tracks.Length == 0 ? null : tracks[Random.Shared.Next(tracks.Length)];
    }

    private static int WordCount(string? text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private static string Slug(string s) =>
        new string(s.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());

    private static string Error(string problem) => Error([problem]);

    private static string Error(IEnumerable<string> problems) =>
        JsonSerializer.Serialize(new { status = "error", problems = problems.ToArray() });

    private static void Log(string message)
    {
        ConsoleColor old = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"  [tool] {message}");
        Console.ForegroundColor = old;
    }
}
