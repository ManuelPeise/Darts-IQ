using Shared.Models.Internal.Game;

namespace Shared.Models.Internal.Bot
{
    /// <summary>Alles, was ein Bot für seinen nächsten Dart wissen muss.</summary>
    /// <param name="State">Aktueller Spielstand (Replay).</param>
    /// <param name="ParticipantIndex">Index des Bots in der Wurfreihenfolge.</param>
    /// <param name="Profile">Profil-Schnappschuss des Teilnehmers.</param>
    /// <param name="Seed">Startwert für diesen Dart – gleicher Seed, gleicher Wurf.</param>
    /// <param name="MatchSeed">Startwert für Bot und Spiel (Form je Aufnahme, unabhängig vom einzelnen Dart).</param>
    public sealed record BotContext(GameState State, int ParticipantIndex, BotProfile Profile, int Seed, int MatchSeed = 0);
}
