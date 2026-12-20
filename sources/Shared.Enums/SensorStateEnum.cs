namespace Shared.Enums
{
    /// <summary>Zustand der Kamera-App (entspricht AppFlow in sources/dartvision).</summary>
    public enum SensorStateEnum
    {
        /// <summary>App startet, Kamera noch nicht bereit.</summary>
        Starting = 0,

        /// <summary>Scheibe wird ausgerichtet; Darts werden nicht erkannt.</summary>
        Calibrating = 1,

        /// <summary>Kalibriert, Erkennung noch nicht gestartet.</summary>
        Ready = 2,

        /// <summary>Darts werden erkannt.</summary>
        Running = 3,

        Paused = 4,

        /// <summary>Störung, Ursache als Text in der Statusmeldung.</summary>
        Error = 5,

        /// <summary>Wartet ungewöhnlich lange auf die leere Scheibe; so lange zählt kein Dart.</summary>
        WaitingForEmpty = 6
    }
}
