using System.Text.Json;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Bots;
using Shared.Models.Entities.Bot;
using Shared.Models.External.Bot;
using Shared.Models.Internal.Bot;

namespace Logic.Bots
{
    public sealed class BotLogic : IBotLogic
    {
        private readonly IBotCatalog _catalog;
        private readonly IUnitOfWork _unitOfWork;

        public BotLogic(IBotCatalog catalog, IUnitOfWork unitOfWork)
        {
            _catalog = catalog;
            _unitOfWork = unitOfWork;
        }

        public IReadOnlyList<BotDto> GetSystemBots()
            => _catalog.SystemBots.OrderBy(b => b.StrengthLevel).ThenBy(b => b.Skill.Overall).Select(ToDto).ToList();

        public async Task<IReadOnlyList<BotDto>> GetMineAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.Bots.GetOwnedAsync(userId, ct)).Select(ToDto).ToList();

        public async Task<IReadOnlyList<BotDto>> GetAvailableAsync(long? userId, CancellationToken ct = default)
        {
            var own = userId is { } id ? await GetMineAsync(id, ct) : [];
            return own.Concat(GetSystemBots()).ToList();
        }

        public async Task<BotDto> CreateAsync(long userId, CreateBotRequest request, CancellationToken ct = default)
        {
            var name = ValidName(request.Name);
            var template = _catalog.Find(request.BaseBotKey?.Trim() ?? "")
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
                Description = $"Eigener Bot – Vorlage: {template.Name}",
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
