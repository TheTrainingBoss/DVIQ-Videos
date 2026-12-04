using DviqMarketing.Core.Data;

namespace DviqMarketing.Core.Media;

/// <summary>
/// Draws a clearly-labelled sample card (car color background plus year/make/model text) with FFmpeg.
/// Used when no image model is configured yet, and by the render self-test.
/// </summary>
public static class PlaceholderImages
{
    public const int Width = 1024;
    public const int Height = 1536;

    public static async Task<byte[]> CreateAsync(Vehicle vehicle, ShotTypes.Shot shot, string workDir, CancellationToken ct = default)
    {
        Directory.CreateDirectory(workDir);
        Ffmpeg.CopyFonts(workDir);

        string id = $"{vehicle.StockNumber}_{shot.Key}";
        string titleFile = $"{id}_title.txt";
        string shotFile = $"{id}_shot.txt";
        string tagFile = $"{id}_tag.txt";
        File.WriteAllText(Path.Combine(workDir, titleFile), $"{vehicle.ModelYear} {vehicle.Make}\n{vehicle.Model}", Ffmpeg.Utf8NoBom);
        File.WriteAllText(Path.Combine(workDir, shotFile), $"{shot.Label}  |  {vehicle.ExteriorColor}", Ffmpeg.Utf8NoBom);
        File.WriteAllText(Path.Combine(workDir, tagFile), "SAMPLE IMAGE", Ffmpeg.Utf8NoBom);

        string color = GuessColor(vehicle.ExteriorColor);
        string outFile = $"{id}.jpg";
        string filter =
            $"color=c={color}:s={Width}x{Height}:d=1,format=rgb24," +
            "vignette=angle=PI/3," +
            $"drawbox=x=0:y=ih*0.58:w=iw:h=ih*0.16:color=black@0.35:t=fill," +
            $"drawtext=fontfile=black.ttf:textfile={titleFile}:expansion=none:fontsize=92:fontcolor=white:line_spacing=12:text_align=C:x=(w-text_w)/2:y=h*0.30:borderw=3:bordercolor=black@0.5," +
            $"drawtext=fontfile=bold.ttf:textfile={shotFile}:expansion=none:fontsize=44:fontcolor=white:x=(w-text_w)/2:y=h*0.64," +
            $"drawtext=fontfile=bold.ttf:textfile={tagFile}:expansion=none:fontsize=34:fontcolor=white@0.8:x=(w-text_w)/2:y=h*0.90";

        await Ffmpeg.RunAsync(
            ["-hide_banner", "-nostdin", "-y", "-loglevel", "error", "-f", "lavfi", "-i", filter, "-frames:v", "1", "-q:v", "3", outFile],
            workDir, ct);

        string outPath = Path.Combine(workDir, outFile);
        byte[] bytes = await File.ReadAllBytesAsync(outPath, ct);
        foreach (string f in new[] { outFile, titleFile, shotFile, tagFile }) File.Delete(Path.Combine(workDir, f));
        return bytes;
    }

    private static string GuessColor(string colorName)
    {
        string c = colorName.ToLowerInvariant();
        (string Key, string Hex)[] palette =
        [
            ("red", "0xA3162B"), ("blue", "0x1F4E9C"), ("green", "0x3E5E3A"), ("white", "0xC9CCD1"),
            ("black", "0x1C1C1E"), ("silver", "0x8A8D91"), ("grey", "0x5F6368"), ("gray", "0x5F6368"),
            ("orange", "0xD9631E"), ("yellow", "0xD9A400"), ("brown", "0x6B4A2B"), ("bronze", "0x7A5A35"), ("gold", "0xA8873E"),
        ];
        foreach ((string key, string hex) in palette)
        {
            if (c.Contains(key)) return hex;
        }
        return "0x4A5568";
    }
}
