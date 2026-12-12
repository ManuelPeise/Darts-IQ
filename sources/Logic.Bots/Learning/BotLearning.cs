using System.Text.Json;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Bots;
using Shared.Models.Entities.Bot;
using Shared.Models.Entities.Game;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Learning
{
    /// <summary>
    /// Nach Spielende: eigene Bots werten das Spiel aus, entwickeln ihr Profil und schreiben einen History-Eintrag.
    /// Speichert nicht selbst – die Änderungen gehen mit dem Spielstand in einer Transaktion in die Datenbank.
    /// </summary>
    public sealed class BotLearning : IBotLearning
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private readonly IUnitOfWork _unitOfWork;
        private readonly IBotCatalog _catalog;

        public BotLearning(IUnitOfWork unitOfWork, IBotCatalog catalog)
        {
            _unitOfWork = unitOfWork;
            _catalog = catalog;
        }

        public async Task LearnFromGameAsync(GameEntity game, GameState state, CancellationToken ct = default)
        {
            foreach (var participant in game.Participants.Where(p => p.BotId != null))
            {
                var bot = await _unitOfWork.Bots.GetByIdAsync(participant.BotId!.Value, ct);
                if (bot == null || await _unitOfWork.Bots.HasLearnedFromAsync(bot.Id, game.Id, ct))
                {
                    continue;
                }

                var current = BotProfileJson.Deserialize(bot.ProfileJson) ?? new BotProfile();
                var template = _catalog.Find(bot.BaseBotKey)
                               ?? (current.BaseSkill is { } baseSkill ? current with { Skill = baseSkill } : current);
                var evidence = GameEvidenceAnalyzer.Analyse(state, participant.Id);
                var (next, changes) = LearningRules.Apply(current, template, evidence);

                bot.ProfileJson = BotProfileJson.Serialize(next);
                if (changes.Count > 0)
                {
                    bot.ProfileVersion++;
                }

                await _unitOfWork.Bots.AddHistoryAsync(new BotHistoryEntity
                {
                    BotId = bot.Id,
                    GameId = game.Id,
                    Won = evidence.Won,
                    ProfileVersion = bot.ProfileVersion,
                    ChangesJson = JsonSerializer.Serialize(changes, Json),
                    Summary = Summary(changes)
                }, ct);
            }
        }

        private static string? Summary(IReadOnlyList<BotChange> changes)
        {
            if (changes.Count == 0) return null;
            var text = string.Join(", ", changes.Select(c => $"{c.Label} {(c.To > c.From ? "+" : "")}{c.To - c.From}"));
            return text.Length <= 200 ? text : text[..197] + "...";
        }
    }
}
