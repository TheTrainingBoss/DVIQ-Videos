using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DviqMarketing.Core.Media;

/// <summary>Locates and runs ffmpeg/ffprobe (installed with: winget install Gyan.FFmpeg).</summary>
public static class Ffmpeg
{
    private static string? _ffmpeg;
    private static string? _ffprobe;

    public static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static string FfmpegExe => _ffmpeg ??= Locate("ffmpeg", null);
    public static string FfprobeExe => _ffprobe ??= Locate("ffprobe", _ffmpeg is null ? null : Path.GetDirectoryName(_ffmpeg));

    /// <summary>Optionally point at a specific ffmpeg.exe (Video:FfmpegPath).</summary>
    public static void Configure(string? ffmpegPath)
    {
        if (string.IsNullOrWhiteSpace(ffmpegPath)) return;
        if (!File.Exists(ffmpegPath)) throw new FileNotFoundException("Video:FfmpegPath does not exist.", ffmpegPath);
        _ffmpeg = ffmpegPath;
        _ffprobe = Locate("ffprobe", Path.GetDirectoryName(ffmpegPath));
    }

    public static async Task RunAsync(IReadOnlyList<string> arguments, string workingDirectory, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(FfmpegExe)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string arg in arguments) psi.ArgumentList.Add(arg);

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Could not start ffmpeg.");
        Task<string> stderr = process.StandardError.ReadToEndAsync(ct);
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        string errors = await stderr;
        await stdout;

        if (process.ExitCode != 0)
        {
            string tail = string.Join(Environment.NewLine, errors.Split('\n').TakeLast(40));
            throw new InvalidOperationException($"ffmpeg failed with exit code {process.ExitCode}:{Environment.NewLine}{tail}");
        }
    }

    public static async Task<double> ProbeDurationAsync(string file, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(FfprobeExe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string a in new[] { "-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", file })
        {
            psi.ArgumentList.Add(a);
        }

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Could not start ffprobe.");
        string output = await process.StandardOutput.ReadToEndAsync(ct);
        await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            ? seconds
            : throw new InvalidOperationException($"ffprobe could not read the duration of {file}.");
    }

    /// <summary>Copies the overlay fonts into the work folder so filter graphs can use short relative paths (no drive-letter escaping).</summary>
    public static void CopyFonts(string workDir)
    {
        string fonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts");
        CopyFirst(Path.Combine(workDir, "bold.ttf"), Path.Combine(fonts, "segoeuib.ttf"), Path.Combine(fonts, "arialbd.ttf"));
        CopyFirst(Path.Combine(workDir, "black.ttf"), Path.Combine(fonts, "seguibl.ttf"), Path.Combine(fonts, "segoeuib.ttf"), Path.Combine(fonts, "arialbd.ttf"));
        CopyFirst(Path.Combine(workDir, "regular.ttf"), Path.Combine(fonts, "segoeui.ttf"), Path.Combine(fonts, "arial.ttf"));
    }

    private static void CopyFirst(string target, params string[] candidates)
    {
        if (File.Exists(target)) return;
        string? source = candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("No usable font found for video overlays.", candidates[0]);
        File.Copy(source, target);
    }

    private static string Locate(string name, string? preferredDirectory)
    {
        string exe = OperatingSystem.IsWindows() ? name + ".exe" : name;
        var candidates = new List<string>();
        if (preferredDirectory is not null) candidates.Add(Path.Combine(preferredDirectory, exe));

        // Process PATH first, then the persisted user/machine PATH (a shell opened before the winget install
        // does not see the updated PATH yet).
        var paths = new List<string?> { Environment.GetEnvironmentVariable("PATH") };
        if (OperatingSystem.IsWindows())
        {
            paths.Add(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User));
            paths.Add(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine));
        }
        foreach (string? path in paths.Where(p => p is not null))
        {
            candidates.AddRange(path!.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(dir => Path.Combine(Environment.ExpandEnvironmentVariables(dir.Trim('"')), exe)));
        }

        // winget locations: the links folder, and the package folder itself (Gyan.FFmpeg_...\ffmpeg-x.y-full_build\bin).
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        candidates.Add(Path.Combine(localAppData, "Microsoft", "WinGet", "Links", exe));
        string packages = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(packages))
        {
            foreach (string package in Directory.GetDirectories(packages, "Gyan.FFmpeg*"))
            {
                candidates.AddRange(Directory.GetDirectories(package)
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                    .Select(d => Path.Combine(d, "bin", exe)));
            }
        }

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException(
                $"{exe} was not found. Install it with 'winget install Gyan.FFmpeg' or set Video:FfmpegPath.");
    }
}
