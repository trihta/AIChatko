using System.Globalization;

namespace AIChatko.Chat;

/// <summary>Checks for names and titles, which other people's screens and AIs will show.</summary>
public static class Labels
{
    public static bool HasLineBreak(string text) => text.Any(c => char.GetUnicodeCategory(c)
        is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    /// <summary>Invisible characters could make two names look the same.</summary>
    public static bool HasInvisible(string text) => HasLineBreak(text) || text.Any(c => char.GetUnicodeCategory(c) == UnicodeCategory.Format);
}
