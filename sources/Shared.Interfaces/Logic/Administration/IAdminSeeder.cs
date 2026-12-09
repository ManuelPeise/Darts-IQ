namespace Shared.Interfaces.Logic.Administration
{
    /// <summary>Legt beim Start einen ersten Administrator an, falls es noch keinen gibt.</summary>
    public interface IAdminSeeder
    {
        Task SeedAsync(CancellationToken ct = default);
    }
}
