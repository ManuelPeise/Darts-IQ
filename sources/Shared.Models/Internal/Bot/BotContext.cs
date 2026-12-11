using Shared.Models.Internal.Game;

namespace Shared.Models.Internal.Bot
{
    /// <summary>Alles, was ein Bot für seinen nächsten Dart wissen muss.</summary>
    /// <param name="State">Aktueller Spielstand (Replay).</param>
    /// <param name="ParticipantIndex">Index des Bots in der Wurfreihenfolge.</param>
    /// <param name="Profile">Profil-Schnappschuss des Teilnehmers.</param>
    /// <param name="Seed">Startwert für den Zufall – gleicher Seed, gleicher Wurf.</param>
    public sealed record BotContext(GameState State, int ParticipantIndex, BotProfile Profile, int Seed);
}
