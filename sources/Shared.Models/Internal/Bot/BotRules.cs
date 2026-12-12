namespace Shared.Models.Internal.Bot
{
    public static class BotRules
    {
        public const int MaxBotsPerOwner = 10;
        public const int NameMinLength = 2;
        public const int NameMaxLength = 50;

        /// <summary>
        /// Summe der 8 Persönlichkeitswerte bei eigenen Bots (Durchschnitt 55) –
        /// wer in einem Merkmal stark sein will, muss woanders Abstriche machen.
        /// </summary>
        public const int PersonalityBudget = 440;

        /// <summary>Schlüssel im Profil-Schnappschuss eigener Bots: "own-{BotId}".</summary>
        public const string OwnKeyPrefix = "own-";
    }
}
