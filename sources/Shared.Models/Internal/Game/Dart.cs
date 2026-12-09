namespace Shared.Models.Internal.Game
{
    /// <summary>
    /// Ein einzelner Dart: Segment 0 (daneben), 1–20 oder 25 (Bull) und Faktor 1 (Single), 2 (Double), 3 (Triple).
    /// 25×1 = Outer Bull (25), 25×2 = Bullseye (50, zählt als Double). 25×3 ist ungültig.
    /// </summary>
    public readonly record struct Dart(int Segment, int Multiplier)
    {
        public const int BullSegment = 25;

        public static readonly Dart Miss = new(0, 1);
        public static readonly Dart OuterBull = new(BullSegment, 1);
        public static readonly Dart Bullseye = new(BullSegment, 2);

        public static Dart S(int segment) => new(segment, 1);
        public static Dart D(int segment) => new(segment, 2);
        public static Dart T(int segment) => new(segment, 3);

        public bool IsValid =>
            (Segment == 0 && Multiplier == 1)
            || (Segment is >= 1 and <= 20 && Multiplier is >= 1 and <= 3)
            || (Segment == BullSegment && Multiplier is 1 or 2);

        public bool IsMiss => Segment == 0;

        /// <summary>Double inkl. Bullseye.</summary>
        public bool IsDouble => IsValid && !IsMiss && Multiplier == 2;

        public int Score => IsValid ? Segment * Multiplier : 0;

        public override string ToString() => Segment switch
        {
            0 => "Miss",
            BullSegment => Multiplier == 2 ? "Bull" : "25",
            _ => (Multiplier switch { 1 => "S", 2 => "D", 3 => "T", _ => "?" }) + Segment
        };

        /// <summary>Liest z. B. "T20", "D16", "S5", "25", "Bull", "Miss".</summary>
        public static Dart Parse(string text)
        {
            var value = text.Trim().ToUpperInvariant();
            switch (value)
            {
                case "MISS" or "0" or "M":
                    return Miss;
                case "BULL" or "BE" or "50" or "DB":
                    return Bullseye;
                case "25" or "SB" or "OB":
                    return OuterBull;
            }

            if (value.Length >= 2 && int.TryParse(value[1..], out var segment))
            {
                var dart = value[0] switch
                {
                    'S' => S(segment),
                    'D' => D(segment),
                    'T' => T(segment),
                    _ => (Dart?)null
                };

                if (dart is { IsValid: true } valid)
                {
                    return valid;
                }
            }

            throw new FormatException($"Ungültiger Dart: \"{text}\".");
        }
    }
}
