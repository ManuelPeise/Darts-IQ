namespace Shared.Models.Internal.Game
{
    /// <summary>Unveränderliche Grunddaten eines Spiels: Einstellungen, Teilnehmer und Anwurf im ersten Leg.</summary>
    /// <param name="StartingParticipantIndex">Wer das erste Leg beginnt (frei gewählt oder Gewinner des Ausbullens). Danach wechselt der Anwurf reihum.</param>
    public sealed record GameSetup(GameSettings Settings, IReadOnlyList<ParticipantInfo> Participants, int StartingParticipantIndex = 0)
    {
        public void Validate()
        {
            var errors = new List<string>(Settings.Validate());

            if (Participants.Count == 0)
            {
                errors.Add("Mindestens ein Teilnehmer ist erforderlich.");
            }

            if (Participants.Select(p => p.Id).Distinct().Count() != Participants.Count)
            {
                errors.Add("Teilnehmer-Ids müssen eindeutig sein.");
            }

            if (StartingParticipantIndex < 0 || StartingParticipantIndex >= Participants.Count)
            {
                errors.Add("Ungültiger Startspieler.");
            }

            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors));
            }
        }
    }
}
