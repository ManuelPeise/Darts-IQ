namespace Shared.Models.External.Bot
{
    /// <summary>Spielstil eines Spielers aus seinen beendeten X01-Spielen – Grundlage für die Vorlage „Wie ich“.</summary>
    public class StyleAnalysisDto
    {
        /// <summary>Genug Daten für ein belastbares Profil?</summary>
        public bool Enough { get; set; }

        /// <summary>Hinweis, wenn noch Spiele fehlen.</summary>
        public string? Message { get; set; }

        public int GamesAnalysed { get; set; }
        public int Darts { get; set; }

        /// <summary>So viele beendete X01-Spiele und Darts braucht die Vorlage „Wie ich“.</summary>
        public int MinGames { get; set; }
        public int MinDarts { get; set; }

        /// <summary>Punkte je Aufnahme weit vor dem Finish (Rest über 170).</summary>
        public double? ScoringAverage { get; set; }

        /// <summary>Trefferquoten in Prozent.</summary>
        public double? TrebleRate { get; set; }
        public double? DoubleRate { get; set; }
        public double? MatchDartRate { get; set; }

        /// <summary>Beste Doubles, z. B. "D16 · 42 %".</summary>
        public List<string> FavoriteDoubles { get; set; } = [];

        public int StrengthLevel { get; set; }
        public BotSkillDto Skill { get; set; } = new();

        /// <summary>Vorschlag (Konstanz, Nervenstärke, Clutch aus den Spielen), ins Budget eingepasst.</summary>
        public BotPersonalityDto Personality { get; set; } = new();
    }
}
