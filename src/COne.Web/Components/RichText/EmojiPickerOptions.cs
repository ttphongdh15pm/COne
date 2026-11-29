using System.Globalization;
using COne.Web.Localization;

namespace COne.Web.Components.RichText;

/// <summary>Texts for the emoji picker in cone-emoji.js (CT-041), shared by the editor and reactions (CT-071).</summary>
public static class EmojiPickerOptions
{
    /// <summary>Emoji groups in the bundled data (scripts/emoji/build-emoji-assets.py); 2 ("component") is left out.</summary>
    public static readonly int[] Groups = [0, 1, 3, 4, 5, 6, 7, 8, 9];

    public static object For(Translator t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return new
        {
            language = t.Culture.TwoLetterISOLanguageName,
            labels = new
            {
                title = t["Emoji_Title"],
                search = t["Emoji_Search"],
                skinTone = t["Emoji_SkinTone"],
                tones = new[] { t["Emoji_Tone0"], t["Emoji_Tone1"], t["Emoji_Tone2"], t["Emoji_Tone3"], t["Emoji_Tone4"], t["Emoji_Tone5"] },
                recent = t["Emoji_Recent"],
                results = t["Emoji_Results"],
                noResults = t["Emoji_NoResults"],
                loadFailed = t["Emoji_LoadFailed"],
                suggestions = t["Emoji_Suggestions"],
                groups = Groups.ToDictionary(g => g.ToString(CultureInfo.InvariantCulture), g => t[$"Emoji_Group{g}"]),
            },
        };
    }
}
