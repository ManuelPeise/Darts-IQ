using System.Text.Json;
using Logic.Bots.Learning;
using Logic.Bots.Style;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Game;
using Shared.Models.Entities.Bot;
using Shared.Models.External.Bot;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Device;
using Shared.Models.Internal.Game;

namespace Logic.Bots
{
    public sealed class BotLogic : IBotLogic
    {
        private readonly IBotCatalog _catalog;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IGameStateProvider _games;

        public BotLogic(IBotCatalog catalog, IUnitOfWork unitOfWork, IGameStateProvider games)
        {
            _catalog = catalog;
            _unitOfWork = unitOfWork;
            _games = games;
        }

        public IReadOnlyList<BotDto> GetSystemBots()
            => _catalog.SystemBots.OrderBy(b => b.StrengthLevel).ThenBy(b => b.Skill.Overall).Select(ToDto).ToList();

        public async Task<IReadOnlyList<BotDto>> GetMineAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.Bots.GetOwnedAsync(userId, ct)).Select(ToDto).ToList();

        public async Task<IReadOnlyList<BotDto>> GetAvailableAsync(GameActor actor, CancellationToken ct = default)
        {
            var own = new List<BotDto>();
            foreach (var ownerId in await BotOwnersAsync(actor, ct))
            {
                own.AddRange(await GetMineAsync(ownerId, ct));
            }

            return own.Concat(GetSystemBots()).ToList();
        }

        /// <summary>Wessen Bots darf der Handelnde einsetzen? Mitglied: die eigenen; Eingabegerät: die der verbundenen Spieler.</summary>
        private async Task<IReadOnlyList<long>> BotOwnersAsync(GameActor actor, CancellationToken ct)
        {
            if (actor.UserId is { } userId)
            {
                return [userId];
            }

            return actor.DeviceId is { } deviceId
                ? (await _unitOfWork.InputDevices.GetActiveSessionsAsync(deviceId, DateTime.UtcNow - DeviceRules.SessionIdleTimeout, ct))
                    .Select(s => s.UserId).Distinct().ToList()
                : [];
        }

        public async Task<BotDto> CreateAsync(long userId, CreateBotRequest request, CancellationToken ct = default)
        {
            var name = ValidName(request.Name);
            var template = request.BaseBotKey?.Trim() == BotRules.StyleTemplateKey
                ? await StyleTemplateAsync(userId, ct)
                : _catalog.Find(request.BaseBotKey?.Trim() ?? "")
                  ?? throw new BotException(BotErrorTypeEnum.InvalidSetup, "Diese Vorlage gibt es nicht.");

            if (await _unitOfWork.Bots.CountOwnedAsync(userId, ct) >= BotRules.MaxBotsPerOwner)
            {
                throw new BotException(BotErrorTypeEnum.LimitReached, $"Du kannst höchstens {BotRules.MaxBotsPerOwner} eigene Bots haben.");
            }

            var personality = request.Personality is { } p ? ValidPersonality(p) : FitIntoBudget(template.Personality);
            var profile = template with
            {
                Key = BotRules.OwnKeyPrefix,
                Name = name,
                Description = template.Key == BotRules.StyleTemplateKey ? "Eigener Bot – spielt wie du" : $"Eigener Bot – Vorlage: {template.Name}",
                Personality = personality
            };

            var entity = new BotEntity
            {
                OwnerUserId = userId,
                Name = name,
                BaseBotKey = template.Key,
                ProfileJson = BotProfileJson.Serialize(profile),
                ProfileVersion = 1
            };
            await _unitOfWork.Bots.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(entity);
        }

        public async Task<BotDto> UpdateAsync(long userId, long botId, UpdateBotRequest request, CancellationToken ct = default)
        {
            var entity = await LoadOwnAsync(userId, botId, ct);
            var name = ValidName(request.Name);
            var profile = Profile(entity) with { Name = name, Personality = ValidPersonality(request.Personality) };

            entity.Name = name;
            entity.ProfileJson = BotProfileJson.Serialize(profile);
            entity.ProfileVersion++;
            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(entity);
        }

        public async Task DeleteAsync(long userId, long botId, CancellationToken ct = default)
        {
            // Gespielte Spiele bleiben erhalten: Name und Profil stehen im Schnappschuss am Teilnehmer.
            _unitOfWork.Bots.Remove(await LoadOwnAsync(userId, botId, ct));
            await _unitOfWork.SaveChangesAsync(ct);
        }

        public async Task<StyleAnalysisDto> AnalyseStyleAsync(long userId, CancellationToken ct = default)
        {
            var style = await LoadStyleAsync(userId, ct);
            var basePersonality = FitIntoBudget(new BotPersonality());
            var (skill, personality, strength) = StyleProfiler.Build(style, basePersonality);
            var dto = ToDto(new BotProfile { Key = BotRules.StyleTemplateKey, Name = "Wie ich", StrengthLevel = strength, Skill = skill, Personality = FitIntoBudget(personality) });

            static double? Percent(int hits, int attempts) => attempts == 0 ? null : Math.Round(100.0 * hits / attempts, 1);
            return new StyleAnalysisDto
            {
                Enough = style.Enough,
                Message = style.Enough ? null : $"Für „Wie ich“ braucht es mindestens {StyleProfiler.MinGames} beendete X01-Spiele mit zusammen {StyleProfiler.MinDarts} Darts.",
                GamesAnalysed = style.Games,
                Darts = style.Darts,
                MinGames = StyleProfiler.MinGames,
                MinDarts = StyleProfiler.MinDarts,
                ScoringAverage = style.ScoringAverage is { } avg ? Math.Round(avg, 1) : null,
                TrebleRate = Percent(style.TrebleHits, style.TrebleAttempts),
                DoubleRate = Percent(style.DoubleHits, style.DoubleAttempts),
                MatchDartRate = Percent(style.MatchDartHits, style.MatchDartAttempts),
                FavoriteDoubles = style.Doubles
                    .Where(d => d.Value.Attempts >= StyleProfiler.MinFieldAttempts && d.Value.Hits > 0)
                    .OrderByDescending(d => (double)d.Value.Hits / d.Value.Attempts)
                    .Take(3)
                    .Select(d => $"{d.Key} · {Math.Round(100.0 * d.Value.Hits / d.Value.Attempts)} %")
                    .ToList(),
                StrengthLevel = strength,
                Skill = dto.Skill,
                Personality = dto.Personality
            };
        }

        public async Task<BotDto> AdoptStyleAsync(long userId, long botId, CancellationToken ct = default)
        {
            var entity = await LoadOwnAsync(userId, botId, ct);
            var current = Profile(entity);
            var style = await LoadStyleAsync(userId, ct);
            if (!style.Enough)
            {
                throw new BotException(BotErrorTypeEnum.InvalidSetup, "Es gibt noch zu wenige beendete X01-Spiele für deinen Spielstil.");
            }

            var (skill, _, strength) = StyleProfiler.Build(style, current.Personality);
            var next = current with
            {
                Key = BotRules.OwnKeyPrefix,
                StrengthLevel = strength,
                Skill = skill,
                BaseSkill = skill,
                Description = "Eigener Bot – spielt wie du",
                // Neuer Ausgangspunkt: angesammelter Lernfortschritt der alten Fähigkeiten verfällt.
                Learning = current.Learning with { Progress = current.Learning.Progress.Where(p => !p.Key.StartsWith("skill.") && !p.Key.StartsWith("field.")).ToDictionary() }
            };

            entity.BaseBotKey = BotRules.StyleTemplateKey;
            entity.ProfileJson = BotProfileJson.Serialize(next);
            entity.ProfileVersion++;
            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(entity);
        }

        public async Task<BotStatsDto> GetStatsAsync(long userId, long botId, CancellationToken ct = default)
        {
            var bot = await LoadOwnAsync(userId, botId, ct);
            var games = await _unitOfWork.Games.GetFinishedX01ForBotAsync(bot.Id, 100, ct);

            // Ein Bot kann in einem Duell auch zweimal antreten (gegen sich selbst) – jeder Teilnehmer zählt.
            var evidence = games
                .SelectMany(g => g.Participants.Where(p => p.BotId == bot.Id).Select(p => GameEvidenceAnalyzer.Analyse(_games.Replay(g), p.Id)))
                .ToList();
            var darts = evidence.Sum(e => e.Darts);
            var doubleAttempts = evidence.Sum(e => e.DoubleAttempts);
            return new BotStatsDto
            {
                Games = evidence.Count,
                Wins = evidence.Count(e => e.Won),
                LegsPlayed = evidence.Sum(e => e.LegsPlayed),
                LegsWon = evidence.Sum(e => e.LegsWon),
                Average = darts == 0 ? null : Math.Round(evidence.Sum(e => e.Points) * 3.0 / darts, 1),
                DoubleRate = doubleAttempts == 0 ? null : Math.Round(100.0 * evidence.Sum(e => e.DoubleHits) / doubleAttempts, 1),
                Count180 = evidence.Sum(e => e.TurnPoints.Count(p => p == 180)),
                Count140Plus = evidence.Sum(e => e.TurnPoints.Count(p => p >= 140)),
                HighestCheckout = evidence.SelectMany(e => e.Checkouts).DefaultIfEmpty().Max() is var max && max > 0 ? max : null
            };
        }

        private async Task<PlayerStyle> LoadStyleAsync(long userId, CancellationToken ct)
        {
            var games = await _unitOfWork.Games.GetFinishedX01WithDartsAsync(userId, BotRules.StyleGames, ct);
            var evidence = games
                .Select(g => (game: g, participant: g.Participants.FirstOrDefault(p => p.UserId == userId)))
                .Where(x => x.participant != null)
                .Select(x => GameEvidenceAnalyzer.Analyse(_games.Replay(x.game), x.participant!.Id))
                .ToList();
            return StyleProfiler.Aggregate(evidence);
        }

        /// <summary>Vorlage „Wie ich“: Fähigkeiten aus den eigenen Spielen, Ausgangspunkt für die Lerngrenzen.</summary>
        private async Task<BotProfile> StyleTemplateAsync(long userId, CancellationToken ct)
        {
            var style = await LoadStyleAsync(userId, ct);
            if (!style.Enough)
            {
                throw new BotException(BotErrorTypeEnum.InvalidSetup, "Es gibt noch zu wenige beendete X01-Spiele für die Vorlage „Wie ich“.");
            }

            var (skill, personality, strength) = StyleProfiler.Build(style, FitIntoBudget(new BotPersonality()));
            return new BotProfile
            {
                Key = BotRules.StyleTemplateKey,
                Name = "Wie ich",
                Archetype = BotArchetypeEnum.Custom,
                StrengthLevel = strength,
                Skill = skill,
                BaseSkill = skill,
                Personality = FitIntoBudget(personality)
            };
        }

        public async Task<IReadOnlyList<BotHistoryDto>> GetHistoryAsync(long userId, long botId, CancellationToken ct = default)
        {
            var bot = await LoadOwnAsync(userId, botId, ct);
            var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            return (await _unitOfWork.Bots.GetHistoryAsync(bot.Id, 30, ct))
                .Select(h => new BotHistoryDto
                {
                    GameId = h.GameId,
                    PlayedAt = h.CreatedAt,
                    Won = h.Won,
                    ProfileVersion = h.ProfileVersion,
                    Changes = (JsonSerializer.Deserialize<List<BotChange>>(h.ChangesJson, json) ?? [])
                        .Select(c => new BotChangeDto { Key = c.Key, Label = c.Label, From = c.From, To = c.To })
                        .ToList()
                })
                .ToList();
        }

        /// <summary>Profil eines eigenen Bots für ein neues Spiel (Schlüssel "own-{Id}", aktueller Name).</summary>
        public static BotProfile Profile(BotEntity entity)
            => (BotProfileJson.Deserialize(entity.ProfileJson) ?? new BotProfile()) with
            {
                Key = BotRules.OwnKeyPrefix + entity.Id,
                Name = entity.Name
            };

        private async Task<BotEntity> LoadOwnAsync(long userId, long botId, CancellationToken ct)
        {
            var entity = await _unitOfWork.Bots.GetByIdAsync(botId, ct);
            return entity != null && entity.OwnerUserId == userId
                ? entity
                : throw new BotException(BotErrorTypeEnum.BotNotFound, "Diesen Bot gibt es nicht.");
        }

        private static string ValidName(string? name)
        {
            var trimmed = name?.Trim() ?? "";
            return trimmed.Length is >= BotRules.NameMinLength and <= BotRules.NameMaxLength
                ? trimmed
                : throw new BotException(BotErrorTypeEnum.InvalidSetup, $"Der Name muss {BotRules.NameMinLength}–{BotRules.NameMaxLength} Zeichen lang sein.");
        }

        public static BotPersonality ValidPersonality(BotPersonalityDto p)
        {
            int[] values = [p.Consistency, p.PressureResistance, p.Confidence, p.Aggression, p.Focus, p.Resilience, p.ClutchFactor, p.Adaptability];
            if (values.Any(v => v is < 0 or > 100))
            {
                throw new BotException(BotErrorTypeEnum.InvalidSetup, "Persönlichkeitswerte liegen zwischen 0 und 100.");
            }

            if (values.Sum() > BotRules.PersonalityBudget)
            {
                throw new BotException(BotErrorTypeEnum.InvalidSetup, $"Zusammen dürfen die Persönlichkeitswerte höchstens {BotRules.PersonalityBudget} ergeben.");
            }

            return new BotPersonality
            {
                Consistency = p.Consistency, PressureResistance = p.PressureResistance, Confidence = p.Confidence,
                Aggression = p.Aggression, Focus = p.Focus, Resilience = p.Resilience, ClutchFactor = p.ClutchFactor,
                Adaptability = p.Adaptability
            };
        }

        /// <summary>Persönlichkeit einer Vorlage, bei Bedarf anteilig auf das Budget gekürzt.</summary>
        public static BotPersonality FitIntoBudget(BotPersonality p)
        {
            var sum = p.Consistency + p.PressureResistance + p.Confidence + p.Aggression + p.Focus + p.Resilience + p.ClutchFactor + p.Adaptability;
            if (sum <= BotRules.PersonalityBudget)
            {
                return p;
            }

            var f = (double)BotRules.PersonalityBudget / sum;
            int Scale(int v) => (int)Math.Floor(v * f);
            return new BotPersonality
            {
                Consistency = Scale(p.Consistency), PressureResistance = Scale(p.PressureResistance), Confidence = Scale(p.Confidence),
                Aggression = Scale(p.Aggression), Focus = Scale(p.Focus), Resilience = Scale(p.Resilience),
                ClutchFactor = Scale(p.ClutchFactor), Adaptability = Scale(p.Adaptability)
            };
        }

        internal static BotDto ToDto(BotEntity entity)
        {
            var dto = ToDto(Profile(entity));
            dto.Id = entity.Id;
            dto.BaseBotKey = entity.BaseBotKey;
            dto.ProfileVersion = entity.ProfileVersion;
            var learning = (BotProfileJson.Deserialize(entity.ProfileJson) ?? new BotProfile()).Learning;
            dto.GamesPlayed = learning.GamesPlayed;
            dto.GamesWon = learning.GamesWon;
            return dto;
        }

        internal static BotDto ToDto(BotProfile p) => new()
        {
            Key = p.Key,
            Name = p.Name,
            Archetype = p.Archetype,
            Description = p.Description,
            StrengthLevel = p.StrengthLevel,
            Skill = new BotSkillDto
            {
                Overall = p.Skill.Overall, Scoring = p.Skill.Scoring, Doubles = p.Skill.Doubles, Bull = p.Skill.Bull,
                Checkout = p.Skill.Checkout, ScoringConsistency = p.Skill.ScoringConsistency
            },
            Personality = new BotPersonalityDto
            {
                Consistency = p.Personality.Consistency, PressureResistance = p.Personality.PressureResistance,
                Confidence = p.Personality.Confidence, Aggression = p.Personality.Aggression, Focus = p.Personality.Focus,
                Resilience = p.Personality.Resilience, ClutchFactor = p.Personality.ClutchFactor, Adaptability = p.Personality.Adaptability
            }
        };
    }
}
