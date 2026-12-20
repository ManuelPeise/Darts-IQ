namespace Shared.Interfaces.Services
{
    /// <summary>
    /// Weckt wartende Anfragen der Kamera-App, sobald es für ihr Board etwas Neues gibt. Im Speicher der API-Instanz –
    /// ohne Weckruf (mehrere Instanzen) kommt die Ansage erst mit der nächsten Anfrage.
    /// </summary>
    public interface IAnnouncementSignal
    {
        /// <summary>Endet mit dem nächsten <see cref="Pulse"/>. Vor dem Nachsehen holen, sonst geht ein Weckruf dazwischen verloren.</summary>
        Task Next(long deviceId);

        void Pulse(long deviceId);
    }
}
