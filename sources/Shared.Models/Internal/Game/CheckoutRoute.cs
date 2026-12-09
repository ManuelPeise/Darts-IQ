namespace Shared.Models.Internal.Game
{
    /// <summary>Ein möglicher Checkout-Weg, z. B. "T20 T20 Bull".</summary>
    public sealed record CheckoutRoute(IReadOnlyList<Dart> Darts)
    {
        public override string ToString() => string.Join(" ", Darts);
    }
}
