using Shared.Models.Internal.Game;

namespace Shared.Interfaces.Logic.Game
{
    /// <summary>
    /// Erfasst Würfe robust: Validierung, Idempotenz (ThrowId), Konflikterkennung (Version),
    /// Undo/Redo nur innerhalb der laufenden Aufnahme, deterministischer Neuaufbau.
    /// Arbeitet rein funktional: liefert neues Log + neuen Stand, speichert nichts.
    /// </summary>
    public interface IThrowEngine
    {
        GameState Replay(GameSetup setup, ThrowLog log);

        ThrowResult Submit(GameSetup setup, ThrowLog log, ThrowCommand command);

        ThrowResult Undo(GameSetup setup, ThrowLog log, UndoCommand command);

        ThrowResult Redo(GameSetup setup, ThrowLog log, RedoCommand command);
    }
}
