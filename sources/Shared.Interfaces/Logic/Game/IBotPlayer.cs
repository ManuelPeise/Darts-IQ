using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>Computer-Gegner: entscheidet über das Ziel und simuliert den Wurf.</summary>
    public interface IBotPlayer
    {
        /// <summary>Wählt das Ziel für den nächsten Dart des Teilnehmers am Zug.</summary>
        Dart ChooseTarget(GameState state, int participantIndex);

        /// <summary>Simuliert, wo der Dart beim gewählten Ziel landet (Stärke 1–5).</summary>
        Dart Throw(Dart target, int level);
    }
}
