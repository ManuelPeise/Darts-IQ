using Shared.Models.Entities.Device;

namespace Shared.Interfaces.Data.Repositories
{
    public interface IBoardVisitRepository : IRepository<BoardVisitEntity>
    {
        /// <summary>Nicht abgeschlossene Aufnahmen eines Boards inkl. Darts, älteste zuerst.</summary>
        Task<IReadOnlyList<BoardVisitEntity>> GetUnfinishedAsync(long deviceId, CancellationToken ct = default);

        Task<BoardVisitEntity?> GetByRoundAsync(long deviceId, Guid roundId, CancellationToken ct = default);

        /// <summary>Dart inkl. Aufnahme und deren Darts.</summary>
        Task<DartDetectionEntity?> GetDetectionAsync(long detectionId, CancellationToken ct = default);

        /// <summary>Dart inkl. Aufnahme.</summary>
        Task<DartDetectionEntity?> GetDetectionByThrowIdAsync(Guid throwId, CancellationToken ct = default);

        /// <summary>Nach <paramref name="after"/> geprüfte oder korrigierte Darts der Kamera (ohne Nachträge), älteste zuerst.</summary>
        Task<IReadOnlyList<DartDetectionEntity>> GetCorrectionsAsync(long deviceId, DateTime after, int take, CancellationToken ct = default);

        /// <summary>Läuft für das Spiel gerade eine Aufnahme der Kamera?</summary>
        Task<bool> HasOpenAsync(long gameId, CancellationToken ct = default);
    }
}
