using Shared.Enums;

namespace Shared.Models.Internal.Bot
{
    /// <summary>
    /// Vollständiges Profil eines Bots. Wird beim Anlegen eines Spiels als Schnappschuss am Teilnehmer gespeichert,
    /// damit spätere Änderungen (Lernen, Katalog) laufende und alte Spiele nicht verändern.
    /// </summary>
    public sealed record BotProfile
    {
        /// <summary>Version des Profilformats – neue Felder bekommen Standardwerte.</summary>
        public const int CurrentFormatVersion = 1;

        public int FormatVersion { get; init; } = CurrentFormatVersion;

        /// <summary>Stabiler Schlüssel, z. B. "professional" (System-Bots).</summary>
        public string Key { get; init; } = null!;

        public string Name { get; init; } = null!;
        public BotArchetypeEnum Archetype { get; init; }
        public string Description { get; init; } = "";

        /// <summary>Vergleichbare Stärke 1–5 (Anzeige, Abbildung der alten Stufen).</summary>
        public int StrengthLevel { get; init; } = 3;

        public BotSkill Skill { get; init; } = new();
        public BotPersonality Personality { get; init; } = new();

        /// <summary>
        /// Ausgangs-Fähigkeiten für die Lerngrenzen, wenn der Bot nicht auf einem System-Bot beruht
        /// (Vorlage „Wie ich“ aus den eigenen Spielen).
        /// </summary>
        public BotSkill? BaseSkill { get; init; }

        /// <summary>Lernstand (nur eigene Bots entwickeln sich weiter).</summary>
        public BotLearningState Learning { get; init; } = new();
    }
}
