using System.Globalization;
using System.Text;

namespace DviqMarketing.Core.Media;

/// <summary>Helpers for preparing on-screen text for FFmpeg drawtext.</summary>
public static class TextLayout
{
    /// <summary>Removes emoji and control characters that the overlay fonts cannot draw.</summary>
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        foreach (Rune rune in text.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            if (rune.Value > 0xFFFF) continue;                          // emoji and other astral symbols
            if (rune.Value is >= 0x2600 and <= 0x27BF) continue;         // misc symbols / dingbats
            if (rune.Value is 0xFE0F or 0x200D) continue;                // emoji variation selector / joiner
            UnicodeCategory cat = Rune.GetUnicodeCategory(rune);
            if (cat is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate)
            {
                sb.Append(' ');
                continue;
            }
            sb.Append(rune.ToString());
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Greedy word wrap; returns the lines joined with '\n'.</summary>
    public static string Wrap(string text, int maxChars, int maxLines = 3)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
        foreach (string word in Sanitize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > maxChars)
            {
                lines.Add(current.ToString());
                current.Clear();
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(word);
        }
        if (current.Length > 0) lines.Add(current.ToString());

        if (lines.Count > maxLines)
        {
            lines = lines.Take(maxLines).ToList();
            lines[^1] = lines[^1].TrimEnd('.', ',') + "...";
        }
        return string.Join('\n', lines);
    }

    /// <summary>Rough characters-per-line for a 1080 px wide frame with side margins.</summary>
    public static int CharsPerLine(int fontSize, int usableWidth = 920) =>
        Math.Max(8, (int)Math.Floor(usableWidth / (fontSize * 0.56)));

    public static int LineCount(string wrapped) => wrapped.Length == 0 ? 0 : wrapped.Count(c => c == '\n') + 1;

    public static string Num(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
