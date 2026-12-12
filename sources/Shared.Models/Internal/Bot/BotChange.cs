namespace Shared.Models.Internal.Bot
{
    /// <summary>Eine sichtbare Änderung durch Lernen, z. B. "skill.doubles" 62 → 63.</summary>
    public sealed record BotChange(string Key, string Label, int From, int To);
}
