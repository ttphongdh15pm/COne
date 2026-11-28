using COne.Contracts.Communities;
using COne.Web.Localization;

namespace COne.Web.Components.Communities;

/// <summary>The default channel is stored as "General" and shown in the user's language.</summary>
public static class ChannelLabels
{
    public static string For(ChannelResponse channel, Translator translator)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(translator);
        return IsUntouchedDefault(channel) ? translator["Channel_General"] : channel.Name;
    }

    /// <summary>Turns the label back into the stored name, so saving an unchanged default channel keeps "General".</summary>
    public static string ToStoredName(ChannelResponse channel, string editedName, Translator translator)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(editedName);
        return IsUntouchedDefault(channel) && editedName.Trim() == For(channel, translator) ? channel.Name : editedName;
    }

    private static bool IsUntouchedDefault(ChannelResponse channel) => channel.IsDefault && channel.Name == ChannelNames.Default;
}
