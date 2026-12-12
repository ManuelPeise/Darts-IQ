using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Learning
{
    /// <summary>
    /// Was ein Bot in einem beendeten Spiel gezeigt hat. Gezielte Felder werden aus dem Rest abgeleitet
    /// (Rest ≤ 40 gerade bzw. 50 → Versuch auf das passende Double/Bull; Rest über 100 → Versuch auf T20).
    /// </summary>
    public sealed record GameEvidence
    {
        public bool IsX01 { get; init; }
        public bool Won { get; init; }
        public int LegsWon { get; init; }
        public bool CameBack { get; init; }
        public bool WonDecider { get; init; }
        public int TrebleAttempts { get; init; }
        public int TrebleHits { get; init; }
        public IReadOnlyDictionary<Dart, (int Attempts, int Hits)> Doubles { get; init; } = new Dictionary<Dart, (int, int)>();
        public double? ThreeDartAverage { get; init; }

        /// <summary>Versuche auf ein Double, die das Spiel entschieden hätten (Match-Darts).</summary>
        public int MatchDartAttempts { get; init; }
        public int MatchDartHits { get; init; }

        /// <summary>Punkte vollständiger Aufnahmen weit vor dem Finish (Rest über 170) – Grundlage für Scoring-Average und Konstanz.</summary>
        public IReadOnlyList<int> ScoringTurns { get; init; } = [];

        public int Darts { get; init; }

        /// <summary>Punkte aller gültigen Aufnahmen (Bust zählt 0) – für den Average über mehrere Spiele.</summary>
        public int Points { get; init; }

        /// <summary>Punkte vollständiger, gültiger Aufnahmen (für 180er, 140+ …).</summary>
        public IReadOnlyList<int> TurnPoints { get; init; } = [];

        /// <summary>Gecheckte Restpunkte je gewonnenem Leg.</summary>
        public IReadOnlyList<int> Checkouts { get; init; } = [];

        public int LegsPlayed { get; init; }

        public int DoubleAttempts => Doubles.Values.Sum(d => d.Attempts);
        public int DoubleHits => Doubles.Values.Sum(d => d.Hits);

        public static GameEvidence Analyse(GameState state, long participantId)
        {
            var won = state.WinnerParticipantId == participantId;
            if (state.Setup.Settings is not X01Settings x01)
            {
                return new GameEvidence { Won = won };
            }

            var doubleOut = x01.OutMode != X01OutModeEnum.Straight;
            var doubles = new Dictionary<Dart, (int Attempts, int Hits)>();
            var scoringTurns = new List<int>();
            var turnPoints = new List<int>();
            var checkouts = new List<int>();
            int trebleAttempts = 0, trebleHits = 0, points = 0, darts = 0, matchAttempts = 0, matchHits = 0, ownLegsWon = 0;

            foreach (var leg in state.Legs)
            {
                var remaining = x01.StartScore;
                var matchLeg = ownLegsWon == x01.LegsToWin - 1;
                foreach (var turn in leg.Turns.Where(t => t.ParticipantId == participantId))
                {
                    var atTurnStart = remaining;
                    foreach (var thrown in turn.Darts)
                    {
                        if (doubleOut && (remaining == 50 || remaining is >= 2 and <= 40 && remaining % 2 == 0))
                        {
                            var target = remaining == 50 ? Dart.Bullseye : Dart.D(remaining / 2);
                            var hit = thrown.Dart == target;
                            var (a, h) = doubles.GetValueOrDefault(target);
                            doubles[target] = (a + 1, h + (hit ? 1 : 0));
                            if (matchLeg)
                            {
                                matchAttempts++;
                                if (hit) matchHits++;
                            }
                        }
                        else if (remaining > 100)
                        {
                            trebleAttempts++;
                            if (thrown.Dart == Dart.T(20)) trebleHits++;
                        }

                        remaining -= thrown.Points;
                    }

                    darts += turn.Darts.Count;
                    if (atTurnStart > 170 && turn.IsComplete && turn.Darts.Count == 3 && !turn.IsBust)
                    {
                        scoringTurns.Add(turn.Points);
                    }

                    if (turn.IsBust)
                    {
                        remaining = atTurnStart;
                    }
                    else
                    {
                        points += turn.Points;
                        if (turn.IsComplete || remaining == 0) turnPoints.Add(turn.Points);
                        if (remaining == 0) checkouts.Add(atTurnStart);
                    }
                }

                if (leg.WinnerParticipantId == participantId)
                {
                    ownLegsWon++;
                }
            }

            // Leg-Verlauf: Rückstand aufgeholt? Entscheidungs-Leg gewonnen?
            var wins = new Dictionary<long, int>();
            var wasBehind = false;
            var wonDecider = false;
            foreach (var leg in state.Legs.Where(l => l.WinnerParticipantId != null))
            {
                var own = wins.GetValueOrDefault(participantId);
                var bestOther = wins.Where(w => w.Key != participantId).Select(w => w.Value).DefaultIfEmpty(0).Max();
                if (leg.WinnerParticipantId == participantId && own == x01.LegsToWin - 1 && bestOther == x01.LegsToWin - 1)
                {
                    wonDecider = true;
                }

                wins[leg.WinnerParticipantId!.Value] = wins.GetValueOrDefault(leg.WinnerParticipantId.Value) + 1;
                if (wins.GetValueOrDefault(participantId) < wins.Where(w => w.Key != participantId).Select(w => w.Value).DefaultIfEmpty(0).Max())
                {
                    wasBehind = true;
                }
            }

            return new GameEvidence
            {
                IsX01 = true,
                Won = won,
                LegsWon = wins.GetValueOrDefault(participantId),
                CameBack = won && wasBehind,
                WonDecider = wonDecider,
                TrebleAttempts = trebleAttempts,
                TrebleHits = trebleHits,
                Doubles = doubles,
                ThreeDartAverage = darts == 0 ? null : points * 3.0 / darts,
                MatchDartAttempts = matchAttempts,
                MatchDartHits = matchHits,
                ScoringTurns = scoringTurns,
                Darts = darts,
                Points = points,
                TurnPoints = turnPoints,
                Checkouts = checkouts,
                LegsPlayed = state.Legs.Count(l => l.WinnerParticipantId != null)
            };
        }
    }
}
