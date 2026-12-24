using System.Globalization;
using System.Text;

namespace AIChatko.Chat;

/// <summary>Checks for names and titles, which other people's screens and AIs will show.</summary>
public static class Labels
{
    public static bool HasLineBreak(string text) => text.Any(c => char.GetUnicodeCategory(c)
        is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    /// <summary>Invisible characters could make two names look the same.</summary>
    public static bool HasInvisible(string text) => HasLineBreak(text)
        || text.EnumerateRunes().Any(r => Rune.GetUnicodeCategory(r) == UnicodeCategory.Format || HangulFillers.Contains(r.Value));

    // Letters by category, but shown as blank space.
    private static readonly int[] HangulFillers = [0x115F, 0x1160, 0x3164, 0xFFA0];
}
