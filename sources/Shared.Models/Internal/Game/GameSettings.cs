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
}
