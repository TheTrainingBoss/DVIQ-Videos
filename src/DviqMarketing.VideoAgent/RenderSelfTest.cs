using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;

namespace DviqMarketing.VideoAgent;

/// <summary>
/// Renders a video from placeholder images and a fixed storyboard. Needs only FFmpeg: no database, no models.
/// Useful to check the video pipeline (and any music you added) before wiring up Foundry.
/// </summary>
public static class RenderSelfTest
{
    public static async Task<string> RunAsync(AppSettings settings, CancellationToken ct)
    {
        Vehicle vehicle = SampleInventory.Vehicles[0];
        string workDir = Path.Combine(Path.GetTempPath(), "dviq-video", "selftest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);

        try
        {
            var files = new List<string>();
            foreach (ShotTypes.Shot shot in ShotTypes.All)
            {
                byte[] bytes = await PlaceholderImages.CreateAsync(vehicle, shot, workDir, ct);
                string file = $"img_{shot.Key}.jpg";
                await File.WriteAllBytesAsync(Path.Combine(workDir, file), bytes, ct);
                files.Add(file);
            }

            string? music = Directory.Exists(RepoPaths.Resolve(settings.Video.MusicFolder))
                ? Directory.GetFiles(RepoPaths.Resolve(settings.Video.MusicFolder), "*.mp3").FirstOrDefault()
                : null;
            if (music is not null) File.Copy(music, Path.Combine(workDir, "music.mp3"), overwrite: true);

            string output = Path.Combine(RepoPaths.Resolve(settings.Video.OutputFolder), "self-test", $"{vehicle.StockNumber}_selftest_9x16.mp4");
            double total = await VideoRenderer.RenderAsync(new RenderRequest
            {
                WorkDir = workDir,
                Scenes =
                [
                    new(files[0], 4.0, "zoom_in", "Hybrid AWD, 8,412 miles"),
                    new(files[1], 3.5, "pan_right", "Power moonroof"),
                    new(files[2], 3.5, "zoom_out", "Toyota Safety Sense 3.0"),
                    new(files[3], 4.0, "pan_up", "Heated seats + wireless CarPlay"),
                ],
                Vehicle = vehicle,
                Dealer = settings.Dealer,
                Hook = "Hybrid power, zero compromise",
                CallToAction = "Book your test drive today",
                OutputFile = output,
                MusicFile = music is null ? null : "music.mp3",
                MusicVolume = settings.Video.MusicVolume,
                EndCardSeconds = settings.Video.EndCardSeconds,
            }, ct);

            Console.WriteLine($"Self-test video: {output} ({total:0.0}s)");
            return output;
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); } catch (IOException) { }
        }
    }
}
