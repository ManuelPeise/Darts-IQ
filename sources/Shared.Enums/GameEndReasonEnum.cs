namespace Shared.Enums
{
    public enum GameEndReasonEnum
    {
        /// <summary>Läuft noch oder regulär nach den Regeln beendet.</summary>
        Regular = 0,

        /// <summary>Ein Spieler hat aufgegeben.</summary>
        Forfeit = 1,

        /// <summary>Gegner war zu lange getrennt, Sieg wurde beansprucht.</summary>
        Timeout = 2
    }
}
