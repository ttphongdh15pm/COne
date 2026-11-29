using System.Globalization;
using System.Text;

namespace COne.Domain.Posts;

/// <summary>FR-52: a reaction is exactly one emoji (one grapheme, skin tones and ZWJ sequences included), not free text.</summary>
public static class EmojiText
{
    public static bool IsSingleEmoji(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > Reaction.MaxEmojiLength || new StringInfo(value).LengthInTextElements != 1)
        {
            return false;
        }

        // Keycaps ("1️⃣") start with a digit; every other emoji starts at a symbol or pictograph code point.
        var first = value.EnumerateRunes().First();
        var isKeycap = value.Contains('⃣', StringComparison.Ordinal);
        return isKeycap || (first.Value >= 0x203C && !Rune.IsLetterOrDigit(first) && !Rune.IsWhiteSpace(first));
    }
}
