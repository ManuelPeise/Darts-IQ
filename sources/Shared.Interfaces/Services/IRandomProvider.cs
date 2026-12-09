namespace Shared.Interfaces.Services
{
    /// <summary>Zufallsquelle (austauschbar für reproduzierbare Tests).</summary>
    public interface IRandomProvider
    {
        /// <summary>Zahl in [0, 1).</summary>
        double NextDouble();

        /// <summary>Ganzzahl in [0, maxExclusive).</summary>
        int Next(int maxExclusive);
    }
}
