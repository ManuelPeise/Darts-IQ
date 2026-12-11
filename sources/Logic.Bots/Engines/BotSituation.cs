using Shared.Enums;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Engines
{
    /// <summary>Aufbereitete Spielsituation aus Sicht des Bots (nur lesend, für Pressure, Form und Zielwahl).</summary>
    public sealed class BotSituation
    {
        public BotSituation(BotContext context)
        {
            Context = context;
            State = context.State;
            Index = context.ParticipantIndex;
            ParticipantId = State.Setup.Participants[Index].Id;
            X01 = State.CurrentLeg as X01LegState;
            X01Settings = State.Setup.Settings as X01Settings;
            LegsToWin = State.Setup.Settings.LegsToWin;

            var leg = State.Legs.FirstOrDefault(l => l.LegNumber == State.CurrentLegNumber);
            OwnCompletedTurns = leg?.Turns.Where(t => t.ParticipantId == ParticipantId && t.IsComplete).ToList() ?? [];
        }

        public BotContext Context { get; }
        public GameState State { get; }
        public int Index { get; }
        public long ParticipantId { get; }
        public X01LegState? X01 { get; }
        public X01Settings? X01Settings { get; }
        public int LegsToWin { get; }

        /// <summary>Abgeschlossene eigene Aufnahmen im laufenden Leg (älteste zuerst).</summary>
        public IReadOnlyList<TurnRecord> OwnCompletedTurns { get; }

        public int Remaining => X01?.GetRemaining(Index) ?? 0;
        public bool DoubleOut => X01Settings?.OutMode != X01OutModeEnum.Straight;
        public int DartsThrownThisTurn => State.DartsInCurrentTurn;

        /// <summary>Mit den restlichen Darts dieser Aufnahme auscheckbar.</summary>
        public bool OnFinish => X01 != null && State.Suggestions.Count > 0;

        public int LegsWon(int index) => State.LegsWon.GetValueOrDefault(State.Setup.Participants[index].Id);
        public int OwnLegsWon => LegsWon(Index);

        public IEnumerable<int> OpponentIndexes => Enumerable.Range(0, State.Setup.Participants.Count).Where(i => i != Index);
    }
}
