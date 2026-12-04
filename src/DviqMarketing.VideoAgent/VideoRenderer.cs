using DviqMarketing.Core.Configuration;
using DviqMarketing.Core.Data;
using DviqMarketing.Core.Media;
using static DviqMarketing.Core.Media.TextLayout;

namespace DviqMarketing.VideoAgent;

public sealed record RenderScene(string ImageFile, double Duration, string Motion, string Caption);

public sealed class RenderRequest
{
    /// <summary>Folder holding the scene images (referenced by file name only).</summary>
    public required string WorkDir { get; init; }
    public required IReadOnlyList<RenderScene> Scenes { get; init; }
    public required Vehicle Vehicle { get; init; }
    public required DealerSettings Dealer { get; init; }
    public required string Hook { get; init; }
    public required string CallToAction { get; init; }
    public required string OutputFile { get; init; }
    public string? VoiceFile { get; init; }
    public string? MusicFile { get; init; }
    public double MusicVolume { get; init; } = 0.22;
    public double VoiceDelaySeconds { get; init; } = 0.6;
    public double EndCardSeconds { get; init; } = 3.0;
}

/// <summary>
/// Deterministic 9:16 renderer: Ken Burns motion on each photo, crossfades, text overlays,
/// a dealer end card, and voiceover mixed over ducked background music. One FFmpeg call.
/// </summary>
public static class VideoRenderer
{
    public const int W = 1080;
    public const int H = 1920;
    public const int Fps = 30;
    public const double Transition = 0.5;

    private static readonly string[] SceneTransitions = ["fade", "smoothleft", "fade", "smoothup", "fade"];

    public static double TotalDuration(IReadOnlyList<double> sceneDurations, double endCard) =>
        sceneDurations.Sum() + endCard - sceneDurations.Count * Transition;

    public static async Task<double> RenderAsync(RenderRequest r, CancellationToken ct = default)
    {
        if (r.Scenes.Count < 1) throw new ArgumentException("At least one scene is required.");
        Ffmpeg.CopyFonts(r.WorkDir);

        int textCounter = 0;
        string TextFile(string content)
        {
            string name = $"text{textCounter++}.txt";
            File.WriteAllText(Path.Combine(r.WorkDir, name), content, Ffmpeg.Utf8NoBom);
            return name;
        }

        int n = r.Scenes.Count;
        double total = TotalDuration(r.Scenes.Select(s => s.Duration).ToList(), r.EndCardSeconds);
        string accent = r.Dealer.AccentColor;

        var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-loglevel", "error" };
        foreach (RenderScene s in r.Scenes) args.AddRange(["-i", s.ImageFile]);
        args.AddRange(["-i", r.Scenes[0].ImageFile]); // end-card background (input n)

        int nextInput = n + 1;
        int? voiceInput = null, musicInput = null;
        if (r.VoiceFile is not null) { args.AddRange(["-i", r.VoiceFile]); voiceInput = nextInput++; }
        if (r.MusicFile is not null) { args.AddRange(["-stream_loop", "-1", "-i", r.MusicFile]); musicInput = nextInput++; }

        var chains = new List<string>();

        // ---- Photo scenes -------------------------------------------------------------------------
        for (int i = 0; i < n; i++)
        {
            RenderScene scene = r.Scenes[i];
            int frames = (int)Math.Round(scene.Duration * Fps);
            (string z, string x, string y) = MotionExpressions(scene.Motion, frames);

            var chain = new List<string>
            {
                $"[{i}:v]scale={2 * W}:{2 * H}:force_original_aspect_ratio=increase",
                $"crop={2 * W}:{2 * H}",
                "setsar=1",
                $"zoompan=z='{z}':x='{x}':y='{y}':d={frames}:s={W}x{H}:fps={Fps}",
                "setpts=PTS-STARTPTS",
            };

            if (i == 0)
            {
                // Hook (top, accent box) and the car title right under it.
                string hook = Wrap(r.Hook.ToUpperInvariant(), CharsPerLine(78), 2);
                const int hookY = 170;
                chain.Add(DrawText(TextFile(hook), "black.ttf", 78, "white", hookY, 0.15, box: $"{accent}@0.92", boxBorder: 26));
                int titleY = hookY + BlockHeight(hook, 78) + 26 + 40;
                string title = Wrap(r.Vehicle.Title, CharsPerLine(54), 2);
                chain.Add(DrawText(TextFile(title), "bold.ttf", 54, "white", titleY, 0.45, box: "black@0.45", boxBorder: 18));
            }

            string caption = Wrap(scene.Caption, CharsPerLine(60), 2);
            if (caption.Length > 0)
            {
                chain.Add(DrawText(TextFile(caption), "bold.ttf", 60, "white", 1390, i == 0 ? 0.8 : 0.3, box: "black@0.55", boxBorder: 26));
            }

            chain.Add("format=yuv420p");
            chain.Add("settb=AVTB");
            chains.Add(string.Join(",", chain) + $"[s{i}]");
        }

        // ---- Dealer end card ---------------------------------------------------------------------
        {
            int frames = (int)Math.Round(r.EndCardSeconds * Fps);
            var chain = new List<string>
            {
                $"[{n}:v]scale={W}:{H}:force_original_aspect_ratio=increase",
                $"crop={W}:{H}",
                "setsar=1",
                $"zoompan=z='1.04+0.04*on/{frames}':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d={frames}:s={W}x{H}:fps={Fps}",
                "setpts=PTS-STARTPTS",
                "gblur=sigma=30",
                "eq=brightness=-0.10:saturation=0.85",
                "drawbox=x=0:y=0:w=iw:h=ih:color=black@0.50:t=fill",
            };

            Vehicle v = r.Vehicle;
            string details = v.Condition == "New"
                ? $"{v.Trim} | Brand new"
                : $"{v.Trim} | {v.MileageText}";
            var blocks = new List<(string Text, string Font, int Size, string Color, string? Box, int GapAfter)>
            {
                (v.Title, "black.ttf", 76, "white", null, 6),
                (details, "regular.ttf", 42, "0xDDDDDD", null, 40),
                (v.PriceText, "black.ttf", 124, "white", null, 44),
                (r.CallToAction, "bold.ttf", 52, "white", $"{accent}@0.95", 70),
                (r.Dealer.Name, "bold.ttf", 58, "white", null, 8),
                (r.Dealer.Phone, "regular.ttf", 46, "white", null, 4),
                (r.Dealer.Website, "regular.ttf", 42, "0xDDDDDD", null, 40),
                ($"Stock {v.StockNumber} | VIN {v.Vin}", "regular.ttf", 30, "0xBBBBBB", null, 0),
            };

            int yCursor = 430;
            double appear = 0.45;
            foreach (var b in blocks)
            {
                string wrapped = Wrap(b.Text, CharsPerLine(b.Size), 2);
                if (wrapped.Length == 0) continue;
                int boxBorder = b.Box is null ? 0 : 22;
                yCursor += boxBorder;
                chain.Add(DrawText(TextFile(wrapped), b.Font, b.Size, b.Color, yCursor, appear, b.Box, boxBorder));
                yCursor += BlockHeight(wrapped, b.Size) + boxBorder + b.GapAfter;
                appear += 0.12;
            }

            chain.Add("format=yuv420p");
            chain.Add("settb=AVTB");
            chains.Add(string.Join(",", chain) + $"[s{n}]");
        }

        // ---- Crossfades: scene 0 -> ... -> scene n-1 -> end card ----------------------------------
        string previous = "s0";
        double length = r.Scenes[0].Duration;
        for (int k = 1; k <= n; k++)
        {
            double nextDuration = k < n ? r.Scenes[k].Duration : r.EndCardSeconds;
            string transition = k == n ? "fadeblack" : SceneTransitions[(k - 1) % SceneTransitions.Length];
            string output = k == n ? "vx" : $"x{k}";
            chains.Add($"[{previous}][s{k}]xfade=transition={transition}:duration={Num(Transition)}:offset={Num(length - Transition)}[{output}]");
            length += nextDuration - Transition;
            previous = output;
        }
        chains.Add($"[vx]fade=t=in:st=0:d=0.3,fade=t=out:st={Num(total - 0.5)}:d=0.5[vout]");

        // ---- Audio: voiceover over ducked music ---------------------------------------------------
        string t = Num(total);
        const string fmt = "aformat=sample_rates=48000:channel_layouts=stereo";
        if (voiceInput is int vi)
        {
            int delayMs = (int)Math.Round(r.VoiceDelaySeconds * 1000);
            string tail = musicInput is null ? "[aout]" : ",asplit=2[vo][vsc]";
            chains.Add($"[{vi}:a]{fmt},adelay={delayMs}:all=1,apad,atrim=0:{t},asetpts=PTS-STARTPTS{tail}");
        }
        if (musicInput is int mi)
        {
            string tail = voiceInput is null ? "[aout]" : "[mus]";
            chains.Add($"[{mi}:a]{fmt},atrim=0:{t},asetpts=PTS-STARTPTS,volume={Num(r.MusicVolume)}," +
                       $"afade=t=in:d=1,afade=t=out:st={Num(Math.Max(0, total - 1.5))}:d=1.5{tail}");
        }
        if (voiceInput is not null && musicInput is not null)
        {
            chains.Add("[mus][vsc]sidechaincompress=threshold=0.02:ratio=8:attack=20:release=400[ducked]");
            chains.Add("[ducked][vo]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.95[aout]");
        }
        if (voiceInput is null && musicInput is null)
        {
            chains.Add($"anullsrc=r=48000:cl=stereo,atrim=0:{t}[aout]");
        }

        string filterGraph = string.Join(";\n", chains);
        File.WriteAllText(Path.Combine(r.WorkDir, "filtergraph.txt"), filterGraph, Ffmpeg.Utf8NoBom); // kept for debugging

        args.AddRange(["-filter_complex", filterGraph, "-map", "[vout]", "-map", "[aout]"]);
        args.AddRange(["-c:v", "libx264", "-preset", "medium", "-crf", "20", "-profile:v", "high", "-pix_fmt", "yuv420p", "-r", $"{Fps}"]);
        args.AddRange(["-c:a", "aac", "-b:a", "192k", "-ar", "48000"]);
        args.AddRange(["-movflags", "+faststart", "-t", t, Path.GetFullPath(r.OutputFile)]);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(r.OutputFile))!);
        await Ffmpeg.RunAsync(args, r.WorkDir, ct);
        return total;
    }

    /// <summary>Rendered height of a wrapped block: drawtext lines are about 1.33x the font size plus line_spacing.</summary>
    private static int BlockHeight(string wrapped, int size) =>
        LineCount(wrapped) * ((int)Math.Ceiling(size * 1.33) + size / 6) - size / 6;

    private static string DrawText(string textFile, string font, int size, string color, int y, double appearAt,
        string? box = null, int boxBorder = 0)
    {
        string a = Num(appearAt);
        string boxPart = box is null ? "" : $":box=1:boxcolor={box}:boxborderw={boxBorder}";
        return $"drawtext=fontfile={font}:textfile={textFile}:expansion=none:fontsize={size}:fontcolor={color}" +
               $":line_spacing={size / 6}:text_align=C:x=(w-text_w)/2:y={y}{boxPart}" +
               $":shadowcolor=black@0.6:shadowx=2:shadowy=2" +
               $":alpha='if(lt(t,{a}),0,min(1,(t-{a})/0.35))'";
    }

    /// <summary>zoompan expressions for the Ken Burns moves (input is pre-scaled to 2x for smooth motion).</summary>
    private static (string Z, string X, string Y) MotionExpressions(string motion, int frames)
    {
        const string cx = "iw/2-(iw/zoom/2)";
        const string cy = "ih/2-(ih/zoom/2)";
        string p = $"on/{frames}";
        return motion.Trim().ToLowerInvariant() switch
        {
            "zoom_out" => ($"1.18-0.18*{p}", cx, cy),
            "pan_left" => ("1.15", $"(iw-iw/zoom)*(1-{p})", cy),
            "pan_right" => ("1.15", $"(iw-iw/zoom)*{p}", cy),
            "pan_up" => ("1.15", cx, $"(ih-ih/zoom)*(1-{p})"),
            "pan_down" => ("1.15", cx, $"(ih-ih/zoom)*{p}"),
            _ => ($"1+0.18*{p}", cx, cy), // zoom_in
        };
    }

    public static readonly IReadOnlySet<string> Motions =
        new HashSet<string> { "zoom_in", "zoom_out", "pan_left", "pan_right", "pan_up", "pan_down" };
}
