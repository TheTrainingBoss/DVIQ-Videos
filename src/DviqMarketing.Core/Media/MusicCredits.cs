namespace DviqMarketing.Core.Media;

/// <summary>
/// Reads the attribution line for a music track from CREDITS.txt in the music folder.
/// Format: a line with the track's file name, followed by indented lines; the first indented line
/// that starts with "Music:" is the credit to put in the post description.
/// </summary>
public static class MusicCredits
{
    public const string FileName = "CREDITS.txt";

    public static string? Find(string musicFolder, string trackFileName)
    {
        string path = Path.Combine(musicFolder, FileName);
        if (!File.Exists(path)) return null;

        bool inBlock = false;
        foreach (string raw in File.ReadLines(path))
        {
            if (raw.Length == 0) continue;
            bool indented = char.IsWhiteSpace(raw[0]);
            string line = raw.Trim();

            if (!indented)
            {
                inBlock = string.Equals(line, trackFileName, StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (inBlock && line.StartsWith("Music:", StringComparison.OrdinalIgnoreCase))
            {
                return line;
            }
        }
        return null;
    }
}
