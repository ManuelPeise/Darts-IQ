using Shared.Enums;
using Shared.Models.Internal.Game;

namespace Logic.Game.Announcements
{
    /// <summary>
    /// Einzige Stelle, die entscheidet, was der Caller sagt – klassisch auf Englisch.
    /// Punkte und Rest gibt es nur bei X01; die übrigen Modi rufen nur den nächsten Spieler auf.
    /// </summary>
    public static class AnnouncementBuilder
    {
        public static IReadOnlyList<Announcement> ForStart(GameSettings settings, string starter)
        {
            var lines = new List<Announcement>
            {
                new(AnnouncementKindEnum.GameStart, "Game On!"),
                new(AnnouncementKindEnum.ThrowFirst, $"{starter}, throw first!")
            };
            if (settings is X01Settings x01)
            {
                lines.Add(Require(starter, x01.StartScore));
            }

            return lines;
        }

        /// <summary>Ansagen zur Aufnahme, die zwischen den beiden Ständen abgeschlossen wurde; leer, wenn keine.</summary>
        /// <param name="nameOf">Gesprochener Name zur Teilnehmer-Id.</param>
        public static IReadOnlyList<Announcement> ForTurn(GameState before, GameState after, Func<long, string> nameOf)
        {
            if (CompletedTurns(after) <= CompletedTurns(before))
            {
                return [];
            }

            if (after.WinnerParticipantId is { } matchWinner)
            {
                // Vorrang vor allem anderen, danach kommt nichts mehr.
                return [new(AnnouncementKindEnum.MatchWon, $"Game shot and the match! {nameOf(matchWinner)}!")];
            }

            var leg = after.Legs.Last(l => l.Turns.Any(t => t.IsComplete));
            var turn = leg.Turns.Last(t => t.IsComplete);
            var lines = new List<Announcement>();

            if (leg.WinnerParticipantId is { } legWinner)
            {
                lines.Add(new(AnnouncementKindEnum.LegWon, $"Game shot! {nameOf(legWinner)}!"));
            }
            else if (turn.IsBust)
            {
                lines.Add(new(AnnouncementKindEnum.Bust, "Bust!"));
            }
            else if (after.Setup.Settings is X01Settings)
            {
                lines.Add(new(AnnouncementKindEnum.Score, turn.Points == 0 ? "No score" : InWords(turn.Points)));
            }

            if (after.CurrentParticipantId is { } next)
            {
                lines.Add(after.CurrentLeg is X01LegState x01
                    ? Require(nameOf(next), x01.GetRemaining(IndexOf(after.Setup, next)))
                    : new(AnnouncementKindEnum.PlayerCall, $"{nameOf(next)} to throw"));
            }

            return lines;
        }

        public static int CompletedTurns(GameState state) => state.Legs.Sum(l => l.Turns.Count(t => t.IsComplete));

        private static Announcement Require(string name, int remaining)
            => new(AnnouncementKindEnum.PlayerCall, $"{name}, you require {remaining}.");

        private static int IndexOf(GameSetup setup, long participantId)
            => setup.Participants.Select((p, i) => (p.Id, i)).First(x => x.Id == participantId).i;

        private static readonly string[] Small =
        [
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen",
            "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
        ];

        private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

        /// <summary>Punkte einer Aufnahme (0–180) in britischer Sprechweise, z. B. „One hundred and eighty“.</summary>
        public static string InWords(int number)
        {
            static string BelowHundred(int n) => n < 20 ? Small[n] : Tens[n / 10] + (n % 10 == 0 ? "" : "-" + Small[n % 10]);

            var words = number < 100
                ? BelowHundred(number)
                : Small[number / 100] + " hundred" + (number % 100 == 0 ? "" : " and " + BelowHundred(number % 100));
            return char.ToUpperInvariant(words[0]) + words[1..];
        }
    }
}
