using Logic.Game.Modes;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;

namespace Logic.Game.Stats
{
    /// <summary>
    /// Berechnet X01-Kennzahlen je Teilnehmer und abgeschlossenem Leg aus dem Spielstand.
    /// Checkout-Versuch = Dart, der bei einem mit einem Dart möglichen Finish geworfen wurde.
    /// </summary>
    public sealed class X01StatsCalculator : IGameStatsCalculator
    {
        private const int First9TurnCount = 3;

        public IReadOnlyList<PlayerLegStats> Calculate(GameState state)
        {
            if (state.Setup.Settings is not X01Settings settings)
            {
                return [];
            }

            var result = new List<PlayerLegStats>();

            foreach (var leg in state.Legs.Where(l => l.WinnerParticipantId != null))
            {
                foreach (var participant in state.Setup.Participants)
                {
                    var turns = leg.Turns.Where(t => t.ParticipantId == participant.Id).OrderBy(t => t.TurnNumber).ToList();
                    result.Add(CalculateLeg(settings, leg, participant.Id, turns));
                }
            }

            return result;
        }

        private static PlayerLegStats CalculateLeg(X01Settings settings, LegRecord leg, long participantId, IReadOnlyList<TurnRecord> turns)
        {
            var remaining = settings.StartScore;
            int attempts = 0, hits = 0, count180 = 0, count140 = 0, count100 = 0;
            int? checkoutScore = null;
            var won = leg.WinnerParticipantId == participantId;

            for (var i = 0; i < turns.Count; i++)
            {
                var turn = turns[i];
                var running = remaining;

                for (var d = 0; d < turn.Darts.Count; d++)
                {
                    if (CheckoutCalculator.GetRoutes(running, 1, settings.OutMode, maxRoutes: 1).Count > 0)
                    {
                        attempts++;
                    }

                    running -= turn.Darts[d].Dart.Score;
                }

                var isWinningTurn = won && i == turns.Count - 1 && !turn.IsBust;
                if (isWinningTurn)
                {
                    hits++;
                    checkoutScore = remaining;
                }

                switch (turn.Points)
                {
                    case 180: count180++; break;
                    case >= 140: count140++; break;
                    case >= 100: count100++; break;
                }

                remaining -= turn.Points;
            }

            var first9 = turns.Take(First9TurnCount).ToList();

            return new PlayerLegStats
            {
                ParticipantId = participantId,
                LegNumber = leg.LegNumber,
                Won = won,
                DartsThrown = turns.Sum(t => t.Darts.Count),
                PointsScored = turns.Sum(t => t.Points),
                First9Darts = first9.Sum(t => t.Darts.Count),
                First9Points = first9.Sum(t => t.Points),
                CheckoutAttempts = attempts,
                CheckoutHits = hits,
                CheckoutScore = checkoutScore,
                Count180 = count180,
                Count140Plus = count140,
                Count100Plus = count100
            };
        }
    }
}
