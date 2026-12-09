using Shared.Interfaces.Services;

namespace Tests.Unit.TestHelpers
{
    /// <summary>Reproduzierbarer Zufall für Tests.</summary>
    public sealed class SeededRandomProvider(int seed) : IRandomProvider
    {
        private readonly Random _random = new(seed);

        public double NextDouble() => _random.NextDouble();

        public int Next(int maxExclusive) => _random.Next(maxExclusive);
    }
}
