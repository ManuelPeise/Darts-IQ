using Shared.Enums;
using Shared.Models.Internal.Device;

namespace Shared.Interfaces.Services
{
    /// <summary>
    /// Laufender Zustand der Kameras. Im Speicher der API-Instanz, weil sich jede Kamera alle paar Sekunden meldet –
    /// bei mehreren Instanzen wäre ein gemeinsamer Speicher (Redis) nötig.
    /// </summary>
    public interface ISensorStatusTracker
    {
        /// <summary>Statusmeldung merken. true, wenn sich für das Board etwas geändert hat (Zustand, Störung, wieder verbunden).</summary>
        bool Report(long sensorId, SensorStateEnum state, string? problem);

        /// <summary>Letzte Meldung; null, wenn sich die Kamera seit dem Start der API nicht gemeldet hat.</summary>
        SensorLiveStatus? Get(long sensorId);

        void Remove(long sensorId);
    }
}
