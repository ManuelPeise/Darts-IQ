using Shared.Enums;

namespace Shared.Models.Internal.Game
{
    /// <summary>Modus-spezifische Einstellungen eines Spiels.</summary>
    public abstract record GameSettings
    {
        public abstract GameModeEnum Mode { get; }

        /// <summary>Anzahl gewonnener Legs, die zum Matchgewinn nötig sind ("First to").</summary>
        public abstract int LegsToWin { get; init; }

        /// <summary>Liefert Fehlermeldungen; leer = gültig.</summary>
        public abstract IReadOnlyList<string> Validate();
    }

    public sealed record X01Settings : GameSettings
    {
        public static readonly IReadOnlyList<int> AllowedStartScores = [301, 501, 701];
        public static readonly IReadOnlyList<int> AllowedLegsToWin = [3, 5, 7, 13];

        public override GameModeEnum Mode => GameModeEnum.X01;

        public int StartScore { get; init; } = 501;

        public X01OutModeEnum OutMode { get; init; } = X01OutModeEnum.Double;

        public override int LegsToWin { get; init; } = 3;

        public override IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();

            if (!AllowedStartScores.Contains(StartScore))
            {
                errors.Add($"Startwert muss {string.Join(", ", AllowedStartScores)} sein.");
            }

            if (!AllowedLegsToWin.Contains(LegsToWin))
            {
                errors.Add($"\"First to\" muss {string.Join(", ", AllowedLegsToWin)} Legs sein.");
            }

            if (!Enum.IsDefined(OutMode))
            {
                errors.Add("Ungültiger Checkout-Modus.");
            }

            return errors;
        }
    }

    public sealed record CricketSettings : GameSettings
    {
        public override GameModeEnum Mode => GameModeEnum.Cricket;

        public override int LegsToWin { get; init; } = 3;

        public override IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (!X01Settings.AllowedLegsToWin.Contains(LegsToWin))
            {
                errors.Add($"\"First to\" muss {string.Join(", ", X01Settings.AllowedLegsToWin)} Legs sein.");
            }

            return errors;
        }
    }

    /// <summary>Basis für Trainingsmodi: genau ein Durchgang.</summary>
    public abstract record TrainingSettings : GameSettings
    {
        public override int LegsToWin { get; init; } = 1;

        public override IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (LegsToWin != 1)
            {
                errors.Add("Trainingsmodi haben genau einen Durchgang.");
            }

            errors.AddRange(ValidateTraining());
            return errors;
        }

        protected virtual IEnumerable<string> ValidateTraining() => [];
    }

    public sealed record AroundTheClockSettings : TrainingSettings
    {
        public override GameModeEnum Mode => GameModeEnum.AroundTheClock;
    }

    public sealed record Bobs27Settings : TrainingSettings
    {
        public override GameModeEnum Mode => GameModeEnum.Bobs27;
    }

    public sealed record SegmentTrainingSettings : TrainingSettings
    {
        public const int MaxDarts = 300;

        public override GameModeEnum Mode => GameModeEnum.SegmentTraining;

        /// <summary>Zielfeld, z. B. D16, T20, S5, Outer Bull, Bullseye. Treffer = exakt dieses Feld.</summary>
        public Dart Target { get; init; } = Dart.D(16);

        /// <summary>Anzahl Darts (Vielfaches von 3).</summary>
        public int DartCount { get; init; } = 30;

        protected override IEnumerable<string> ValidateTraining()
        {
            if (!Target.IsValid || Target.IsMiss)
            {
                yield return "Ungültiges Zielfeld.";
            }

            if (DartCount < 3 || DartCount > MaxDarts || DartCount % 3 != 0)
            {
                yield return $"Anzahl Darts muss ein Vielfaches von 3 zwischen 3 und {MaxDarts} sein.";
            }
        }
    }
}
