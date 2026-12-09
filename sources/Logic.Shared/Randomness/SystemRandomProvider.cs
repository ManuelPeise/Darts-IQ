using Shared.Interfaces.Services;

namespace Logic.Shared.Randomness
{
    public sealed class SystemRandomProvider : IRandomProvider
    {
        public double NextDouble() => System.Random.Shared.NextDouble();

        public int Next(int maxExclusive) => System.Random.Shared.Next(maxExclusive);
    }
}
