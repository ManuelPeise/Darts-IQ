using Shared.Interfaces.Logic.Game;
using Shared.Models.Internal.Game;
using Logic.Game.Modes;

namespace Logic.Game.Engine
{
    /// <summary>
    /// Baut den Spielstand deterministisch aus Einstellungen und gültigen Darts auf.
    /// Verwaltet Aufnahmen (max. 3 Darts), Spielerwechsel, Legs, Anwurf-Wechsel und Matchgewinn.
    /// </summary>
    internal static class GameReplayer
    {
        public const int DartsPerTurn = 3;

        public static GameState Build(GameSetup setup, ThrowLog log)
        {
            setup.Validate();

            var mode = GameModeFactory.Create(setup.Settings);
            var participants = setup.Participants;
            var count = participants.Count;
            var legsWon = new int[count];

            var legs = new List<LegBuilder>();
            var legIndex = 0;
            var current = setup.StartingParticipantIndex;
            var leg = StartLeg(mode, setup, legs, legIndex, current);
            TurnBuilder? turn = null;
            var turnNumber = 0;
            int? winnerIndex = null;

            foreach (var recorded in log.ActiveDarts)
            {
                if (winnerIndex != null)
                {
                    throw new InvalidOperationException($"Dart {recorded.Sequence} wurde nach Spielende erfasst.");
                }

                if (recorded.ParticipantId != participants[current].Id)
                {
                    throw new InvalidOperationException($"Dart {recorded.Sequence} gehört nicht zum Spieler am Zug.");
                }

                if (!recorded.Dart.IsValid)
                {
                    throw new InvalidOperationException($"Dart {recorded.Sequence} ist ungültig.");
                }

                if (turn == null)
                {
                    turnNumber++;
                    turn = new TurnBuilder(participants[current].Id, turnNumber);
                    legs[legIndex].Turns.Add(turn);
                }

                var outcome = mode.ApplyDart(leg, current, recorded.Dart);
                turn.Darts.Add(new ThrownDart(recorded.Sequence, recorded.Dart, outcome.Points));

                if (outcome.IsLegWon)
                {
                    turn.IsComplete = true;
                    turn = null;
                    legs[legIndex].WinnerParticipantId = participants[current].Id;
                    legsWon[current]++;

                    if (legsWon[current] >= setup.Settings.LegsToWin)
                    {
                        winnerIndex = current;
                        continue;
                    }

                    // Neues Leg: Anwurf wechselt reihum.
                    legIndex++;
                    turnNumber = 0;
                    current = (setup.StartingParticipantIndex + legIndex) % count;
                    leg = StartLeg(mode, setup, legs, legIndex, current);
                }
                else if (outcome.IsBust || turn.Darts.Count == DartsPerTurn)
                {
                    turn.IsBust = outcome.IsBust;
                    turn.IsComplete = true;
                    turn = null;
                    current = (current + 1) % count;
                    mode.BeginTurn(leg, current);
                }
            }

            var finished = winnerIndex != null;
            var dartsInTurn = turn?.Darts.Count ?? 0;

            return new GameState
            {
                Setup = setup,
                Version = log.Version,
                Legs = legs.Select(l => l.Build()).ToList(),
                LegsWon = participants.Select((p, i) => (p.Id, legsWon[i])).ToDictionary(x => x.Id, x => x.Item2),
                CurrentLegNumber = legIndex + 1,
                CurrentParticipantId = finished ? null : participants[current].Id,
                DartsInCurrentTurn = finished ? 0 : dartsInTurn,
                WinnerParticipantId = finished ? participants[winnerIndex!.Value].Id : null,
                CurrentLeg = leg,
                Suggestions = finished ? [] : mode.GetSuggestions(leg, current, DartsPerTurn - dartsInTurn),
                LastActiveSequence = log.LastActiveSequence,
                LockedThroughSequence = log.LockedThroughSequence,
                CanUndo = log.LastActiveSequence > log.LockedThroughSequence,
                CanRedo = ThrowEngine.FindRedoCandidate(log) != null
            };
        }

        private static LegState StartLeg(IGameMode mode, GameSetup setup, List<LegBuilder> legs, int legIndex, int starter)
        {
            legs.Add(new LegBuilder(legIndex + 1, setup.Participants[starter].Id));
            var leg = mode.CreateLeg(setup.Participants);
            mode.BeginTurn(leg, starter);
            return leg;
        }

        private sealed class LegBuilder(int legNumber, long starterId)
        {
            public List<TurnBuilder> Turns { get; } = [];
            public long? WinnerParticipantId { get; set; }

            public LegRecord Build() => new(legNumber, starterId, WinnerParticipantId, Turns.Select(t => t.Build()).ToList());
        }

        private sealed class TurnBuilder(long participantId, int turnNumber)
        {
            public List<ThrownDart> Darts { get; } = [];
            public bool IsBust { get; set; }
            public bool IsComplete { get; set; }

            public TurnRecord Build() => new(participantId, turnNumber, Darts.ToList(), IsBust, IsComplete);
        }
    }
}
