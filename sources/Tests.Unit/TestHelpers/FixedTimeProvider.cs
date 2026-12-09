namespace Tests.Unit.TestHelpers
{
    /// <summary>Feste, verstellbare Uhrzeit für Tests.</summary>
    public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
