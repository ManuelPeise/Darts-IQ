using Shared.Enums;
using Shared.Interfaces.Logic.Bots;
using Shared.Models.Internal.Bot;

namespace Logic.Bots
{
    /// <summary>
    /// Zentrale Definition der System-Bots. Die Schlüssel sind stabil (gespeichert an Spielteilnehmern) –
    /// Werte dürfen angepasst werden, sie wirken nur auf neue Spiele.
    /// Die Stärke 1–5 bildet die frühere Stufen-Auswahl ab: Rookie (1) … Professional/Machine (5).
    /// </summary>
    public sealed class SystemBotCatalog : IBotCatalog
    {
        public IReadOnlyList<BotProfile> SystemBots { get; } =
        [
            new()
            {
                Key = "rookie", Name = "The Rookie", Archetype = BotArchetypeEnum.Rookie, StrengthLevel = 1,
                Description = "Wirft noch nicht lange. Viel Herz, wenig Treffer – ideal zum Einsteigen.",
                Skill = new() { Overall = 15, Scoring = 15, Doubles = 15, Bull = 10, Checkout = 15, ScoringConsistency = 25 },
                Personality = new() { Consistency = 25, PressureResistance = 35, Confidence = 40, Aggression = 40, Focus = 30, Resilience = 60, ClutchFactor = 35, Adaptability = 30 }
            },
            new()
            {
                Key = "gambler", Name = "The Gambler", Archetype = BotArchetypeEnum.Gambler, StrengthLevel = 2,
                Description = "Geht jedes Risiko. An guten Tagen gefährlich, an schlechten völlig daneben.",
                Skill = new() { Overall = 35, Scoring = 45, Doubles = 30, Bull = 45, Checkout = 30, ScoringConsistency = 20 },
                Personality = new() { Consistency = 20, PressureResistance = 50, Confidence = 75, Aggression = 95, Focus = 35, Resilience = 55, ClutchFactor = 55, Adaptability = 40 }
            },
            new()
            {
                Key = "choker", Name = "The Choker", Archetype = BotArchetypeEnum.Choker, StrengthLevel = 3,
                Description = "Technisch stark – bis es um etwas geht. Bei Match-Darts zittert die Hand.",
                Skill = new() { Overall = 60, Scoring = 65, Doubles = 55, Bull = 50, Checkout = 55, ScoringConsistency = 50 },
                Personality = new() { Consistency = 45, PressureResistance = 10, Confidence = 40, Aggression = 45, Focus = 50, Resilience = 35, ClutchFactor = 10, Adaptability = 45 }
            },
            new()
            {
                Key = "comeback-king", Name = "The Comeback King", Archetype = BotArchetypeEnum.ComebackKing, StrengthLevel = 3,
                Description = "Liegt oft hinten und kommt trotzdem zurück. Rückstände machen ihn nur stärker.",
                Skill = new() { Overall = 50, Scoring = 50, Doubles = 55, Bull = 50, Checkout = 55, ScoringConsistency = 40 },
                Personality = new() { Consistency = 40, PressureResistance = 75, Confidence = 65, Aggression = 60, Focus = 60, Resilience = 95, ClutchFactor = 85, Adaptability = 70 }
            },
            new()
            {
                Key = "scorer", Name = "The Scorer", Archetype = BotArchetypeEnum.Scorer, StrengthLevel = 4,
                Description = "Lebt in der Triple 20. Hohe Aufnahmen, aber am Double lässt er Darts liegen.",
                Skill = new() { Overall = 70, Scoring = 88, Doubles = 45, Bull = 55, Checkout = 40, ScoringConsistency = 65, FieldModifiers = new Dictionary<string, int> { ["T20"] = 6 } },
                Personality = new() { Consistency = 60, PressureResistance = 50, Confidence = 70, Aggression = 80, Focus = 55, Resilience = 55, ClutchFactor = 45, Adaptability = 45 }
            },
            new()
            {
                Key = "finisher", Name = "The Finisher", Archetype = BotArchetypeEnum.Finisher, StrengthLevel = 4,
                Description = "Punktet solide, checkt eiskalt. Lieblingsdoppel: D16.",
                Skill = new() { Overall = 65, Scoring = 55, Doubles = 85, Bull = 70, Checkout = 90, ScoringConsistency = 60, FieldModifiers = new Dictionary<string, int> { ["D16"] = 8, ["D8"] = 4 } },
                Personality = new() { Consistency = 65, PressureResistance = 80, Confidence = 65, Aggression = 35, Focus = 85, Resilience = 60, ClutchFactor = 80, Adaptability = 65 }
            },
            new()
            {
                Key = "professional", Name = "The Professional", Archetype = BotArchetypeEnum.Professional, StrengthLevel = 5,
                Description = "Konstant auf hohem Niveau, starkes Checkout, kaum aus der Ruhe zu bringen.",
                Skill = new() { Overall = 82, Scoring = 82, Doubles = 80, Bull = 70, Checkout = 85, ScoringConsistency = 80 },
                Personality = new() { Consistency = 80, PressureResistance = 85, Confidence = 75, Aggression = 50, Focus = 80, Resilience = 70, ClutchFactor = 75, Adaptability = 70 }
            },
            new()
            {
                Key = "machine", Name = "The Machine", Archetype = BotArchetypeEnum.Machine, StrengthLevel = 5,
                Description = "Wirft wie ein Uhrwerk. Keine Emotionen, keine Schwankungen – nur Zahlen.",
                Skill = new() { Overall = 90, Scoring = 90, Doubles = 82, Bull = 75, Checkout = 80, ScoringConsistency = 97 },
                Personality = new() { Consistency = 98, PressureResistance = 70, Confidence = 50, Aggression = 30, Focus = 95, Resilience = 50, ClutchFactor = 50, Adaptability = 20 }
            }
        ];

        public BotProfile? Find(string key)
            => SystemBots.FirstOrDefault(b => string.Equals(b.Key, key, StringComparison.OrdinalIgnoreCase));
    }
}
