using Shared.Enums;
using Shared.Models.External.Device;
using Shared.Models.External.Game;

namespace Logic.Devices
{
    /// <summary>Kürzt den Spielstand auf das, was die Kamera-App anzeigt.</summary>
    public static class SensorGameMapper
    {
        public static SensorGameDto Map(GameStateDto state)
        {
            var finished = state.Status == GameStatusEnum.Finished;
            var turn = state.Legs.SelectMany(l => l.Turns).LastOrDefault(t => t.Darts.Count > 0);
            return new SensorGameDto
            {
                GameId = state.GameId,
                Version = state.Version,
                Title = Title(state),
                IsManual = state.InputMode == GameInputModeEnum.Manual,
                IsFinished = finished,
                Players = state.Participants.Select(p => new SensorPlayerDto
                {
                    Name = p.Name,
                    LegsWon = p.LegsWon,
                    Value = Value(state.Mode, p),
                    IsCurrent = !finished && p.Id == state.CurrentParticipantId,
                    IsWinner = p.Id == state.WinnerParticipantId
                }).ToList(),
                Checkout = state.Suggestions.Count > 0 ? state.Suggestions[0] : null,
                LastTurn = turn == null ? null : Map(turn, state.Participants.First(p => p.Id == turn.ParticipantId))
            };
        }

        private static SensorTurnDto Map(TurnDto turn, ParticipantStateDto player) => new()
        {
            PlayerName = player.Name,
            IsBot = player.Type == ParticipantTypeEnum.Bot,
            Points = turn.Points,
            IsBust = turn.IsBust,
            Darts = turn.Darts.Select(d => new SensorDartDto { Label = d.Label, Segment = d.Segment, Multiplier = d.Multiplier }).ToList()
        };

        private static string Title(GameStateDto state) => state.Mode switch
        {
            GameModeEnum.X01 => $"{state.X01?.StartScore} · Leg {state.CurrentLegNumber} · First to {state.X01?.LegsToWin}",
            GameModeEnum.Cricket => $"Cricket · Leg {state.CurrentLegNumber} · First to {state.Cricket?.LegsToWin}",
            GameModeEnum.AroundTheClock => "Around the Clock",
            GameModeEnum.Bobs27 => "Bob's 27",
            _ => "Segment-Training"
        };

        private static string Value(GameModeEnum mode, ParticipantStateDto p) => (mode switch
        {
            GameModeEnum.X01 => p.Remaining?.ToString(),
            GameModeEnum.AroundTheClock => p.Target,
            _ => p.Score?.ToString()
        }) ?? "–";
    }
}
