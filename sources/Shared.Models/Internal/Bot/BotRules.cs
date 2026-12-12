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

        /// <summary>Vorlage „Wie ich“: Profil aus den eigenen Spielen statt aus einem System-Bot.</summary>
        public const string StyleTemplateKey = "me";

        /// <summary>So viele der letzten X01-Spiele fließen in die Spielstil-Analyse ein.</summary>
        public const int StyleGames = 50;

        /// <summary>Mindestdaten für ein belastbares Spielstil-Profil.</summary>
        public const int StyleMinGames = 3;
        public const int StyleMinDarts = 90;
    }
}
