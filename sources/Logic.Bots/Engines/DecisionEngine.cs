using Logic.Bots.Simulation;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Game;

namespace Logic.Bots.Engines
{
    /// <summary>
    /// Zielwahl X01 nach den eigenen Stärken: beste Checkout-Route für diesen Bot, Lieblingsdouble beim Stellen,
    /// bevorzugtes Scoring-Feld. Andere Modi: null (dann gilt die bewährte Zielwahl des SimpleBot).
    /// </summary>
    public static class DecisionEngine
    {
        /// <summary>Unterhalb dieses Checkout-Skills nimmt der Bot einfach den Standardweg.</summary>
        public const int RouteSkillThreshold = 40;

        /// <summary>Doubles, über die gern gestellt wird (bei gleicher Feldstärke in dieser Reihenfolge).</summary>
        private static readonly int[] PreferredDoubles = [16, 20, 8, 18, 12, 10, 4, 2, 14, 6];

        public static Dart? ChooseTarget(BotSituation s)
        {
            if (s.X01 == null)
            {
                return null;
            }

            var skill = s.Context.Profile.Skill;
            if (s.State.Suggestions.Count > 0)
            {
                return ChooseRoute(s).Darts[0];
            }

            var remaining = s.Remaining;
            if (remaining > 60 || !s.DoubleOut)
            {
                return ScoringTarget(skill);
            }

            // Kein Checkout in dieser Aufnahme: auf das Lieblingsdouble stellen.
            foreach (var d in FavoriteDoubles(skill))
            {
                var rest = remaining - 2 * d;
                if (rest is >= 1 and <= 20)
                {
                    return Dart.S(rest);
                }
            }

            return null;
        }

        /// <summary>Route mit der höchsten Erfolgschance für diesen Bot; Aggression bevorzugt kürzere Wege.</summary>
        public static CheckoutRoute ChooseRoute(BotSituation s)
        {
            var profile = s.Context.Profile;
            var routes = s.State.Suggestions;
            if (routes.Count == 1 || profile.Skill.Checkout < RouteSkillThreshold)
            {
                return routes[0];
            }

            return routes
                .Select((route, order) => (route, order, value: RouteValue(route, profile)))
                .OrderByDescending(r => r.value)
                .ThenBy(r => r.order)
                .First().route;
        }

        public static double RouteValue(CheckoutRoute route, BotProfile profile)
        {
            var probability = route.Darts.Aggregate(1.0, (p, d) => p * ThrowSimulator.HitProbability(d, SkillModel.FieldSigma(profile.Skill, d)));
            var shortBonus = (3 - route.Darts.Count) * 0.05 * profile.Personality.Aggression / 100.0;
            return probability * (1 + shortBonus);
        }

        /// <summary>T20 – außer der Bot ist auf der T19 nachweislich stärker.</summary>
        public static Dart ScoringTarget(BotSkill skill)
            => skill.FieldModifiers.GetValueOrDefault("T19") > skill.FieldModifiers.GetValueOrDefault("T20") ? Dart.T(19) : Dart.T(20);

        public static IEnumerable<int> FavoriteDoubles(BotSkill skill)
            => PreferredDoubles
                .Select((d, order) => (d, order, modifier: skill.FieldModifiers.GetValueOrDefault($"D{d}")))
                .OrderByDescending(x => x.modifier)
                .ThenBy(x => x.order)
                .Select(x => x.d);
    }
}
