using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Devices;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.External.Device;
using Shared.Models.Internal;
using Shared.Models.Internal.Device;
using Shared.Models.Internal.Game;

namespace Logic.Devices
{
    /// <summary>
    /// Ablauf einer Aufnahme: Open (Darts stecken) → Ziehen → AwaitingReview (Prüfung je nach Spiel) → AwaitingDarts
    /// (fehlende Darts) → Closed (gebucht). Korrigieren geht bis einschließlich der Prüfung.
    /// Jede Änderung (neuer Dart, Korrektur, Nachtrag, Ziehen, Prüfung) ändert nur die Aufnahme; danach wird das Spiel daran
    /// angeglichen (<see cref="ProcessAsync"/>). So gibt es für alle Fälle nur einen Weg in den Spielstand.
    /// </summary>
    public class DetectionLogic : IDetectionLogic
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IGameLogic _games;
        private readonly IGameNotifier _notifier;
        private readonly TimeProvider _time;

        public DetectionLogic(IUnitOfWork unitOfWork, IGameLogic games, IGameNotifier notifier, TimeProvider time)
        {
            _unitOfWork = unitOfWork;
            _games = games;
            _notifier = notifier;
            _time = time;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        // ------------------------------------------------------------------ Kamera

        public async Task<DetectedDartResponse> SubmitAsync(long sensorId, DetectedDartRequest request, CancellationToken ct = default)
        {
            var device = await LoadSensorDeviceAsync(sensorId, ct);
            var dart = ToDart(request.Segment, request.Multiplier);
            var throwId = request.ThrowId!.Value;

            // Wiederholung nach Netzfehler: nichts doppelt zählen.
            var known = await _unitOfWork.BoardVisits.GetDetectionByThrowIdAsync(throwId, ct);
            if (known != null)
            {
                // Gespeichert, aber noch nicht gezählt (Konflikt beim ersten Versuch): jetzt nachholen.
                if (known.Visit.DeviceId == device.Id && known.Outcome == DetectionOutcomeEnum.Held)
                {
                    await ProcessAsync(device, ct);
                }

                return new DetectedDartResponse { Outcome = known.Visit.DeviceId == device.Id ? known.Outcome : DetectionOutcomeEnum.Ignored };
            }

            var visit = await _unitOfWork.BoardVisits.GetByRoundAsync(device.Id, request.RoundId!.Value, ct);
            if (visit == null)
            {
                // Neue Aufnahme heißt: Die vorige Scheibe war leer, auch wenn die Meldung dazu fehlt.
                await PullAllAsync(device.Id, ct);
                visit = new BoardVisitEntity { DeviceId = device.Id, RoundId = request.RoundId.Value };
                await _unitOfWork.BoardVisits.AddAsync(visit, ct);
            }

            var detection = new DartDetectionEntity
            {
                Visit = visit,
                ThrowId = throwId,
                Order = visit.Detections.Count,
                DetectedSegment = dart.Segment,
                DetectedMultiplier = dart.Multiplier,
                Segment = dart.Segment,
                Multiplier = dart.Multiplier,
                IsEstimated = request.IsEstimated,
                IsLate = TimeSpan.FromMilliseconds(Math.Min(request.AgeMs, int.MaxValue)) > DetectionRules.MaxAge,
                PositionXMm = request.PositionXMm,
                PositionYMm = request.PositionYMm,
                // Aufnahme schon abgeschlossen (z. B. am Board), die Darts stecken aber noch.
                Outcome = visit.PulledAt != null ? DetectionOutcomeEnum.Extra : DetectionOutcomeEnum.Held
            };
            visit.Detections.Add(detection);
            visit.Version++;

            if (visit.PulledAt != null)
            {
                detection.IsRemoved = true;
            }

            // Zuerst speichern: Die Reihenfolge der Aufnahmen hängt an ihrer Id.
            await _unitOfWork.SaveChangesAsync(ct);
            await ProcessAsync(device, ct);
            return new DetectedDartResponse { Outcome = detection.Outcome };
        }

        public async Task EndRoundAsync(long sensorId, Guid roundId, CancellationToken ct = default)
        {
            var device = await LoadSensorDeviceAsync(sensorId, ct);
            var visit = await _unitOfWork.BoardVisits.GetByRoundAsync(device.Id, roundId, ct);
            if (visit != null && visit.Status != BoardVisitStatusEnum.Open)
            {
                return; // Wiederholung oder am Board abgeschlossen
            }

            await PullAllAsync(device.Id, ct);
            await ProcessAsync(device, ct);
        }

        public async Task ResumeAsync(long deviceId, CancellationToken ct = default)
        {
            if ((await _unitOfWork.BoardVisits.GetUnfinishedAsync(deviceId, ct)).Count == 0)
            {
                return;
            }

            try
            {
                await ProcessAsync(await LoadDeviceAsync(deviceId, ct), ct);
            }
            catch (ConcurrencyConflictException)
            {
                // Gleichzeitig kam etwas von der Kamera; deren Anfrage gleicht das Spiel selbst an. Der Wurf des Bots steht.
            }
        }

        // ------------------------------------------------------------------ Board

        public async Task<CurrentVisitDto> SetActiveGameAsync(long deviceId, long? gameId, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            if (device.ActiveGameId == gameId)
            {
                return await GetCurrentAsync(device, ct);
            }

            if (gameId is { } id)
            {
                await _games.GetStateAsync(GameActor.Device(deviceId), id, ct); // wirft, wenn das Spiel nicht zum Board gehört
            }

            foreach (var visit in await _unitOfWork.BoardVisits.GetUnfinishedAsync(deviceId, ct))
            {
                Discard(visit);
            }

            device.ActiveGameId = gameId;
            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(deviceId, ct);
            await _notifier.AnnouncedAsync(deviceId, ct); // die App wartet evtl. noch auf das vorige Spiel
            return await GetCurrentAsync(device, ct);
        }

        public async Task<CurrentVisitDto> GetCurrentAsync(long deviceId, CancellationToken ct = default)
            => await GetCurrentAsync(await LoadDeviceAsync(deviceId, ct), ct);

        public async Task<CurrentVisitDto> CorrectAsync(long deviceId, long detectionId, VisitDartRequest request, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            var dart = ToDart(request.Segment, request.Multiplier);
            var detection = await LoadCorrectableAsync(deviceId, detectionId, ct);

            if (request is { PositionXMm: not null, PositionYMm: not null })
            {
                detection.PositionXMm = request.PositionXMm;
                detection.PositionYMm = request.PositionYMm;
            }
            else if (new Dart(detection.Segment, detection.Multiplier) != dart)
            {
                // Die Lage gehörte zum falsch erkannten Feld.
                detection.PositionXMm = null;
                detection.PositionYMm = null;
            }

            detection.Segment = dart.Segment;
            detection.Multiplier = dart.Multiplier;
            detection.IsRemoved = false;
            detection.CorrectedAt = Now;
            return await SaveAndProcessAsync(device, detection.Visit, ct);
        }

        public async Task<CurrentVisitDto> RemoveAsync(long deviceId, long detectionId, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            var detection = await LoadCorrectableAsync(deviceId, detectionId, ct);
            detection.IsRemoved = true;
            detection.CorrectedAt = Now;
            return await SaveAndProcessAsync(device, detection.Visit, ct);
        }

        public async Task<CurrentVisitDto> AddAsync(long deviceId, long visitId, AddVisitDartRequest request, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            var dart = ToDart(request.Segment, request.Multiplier);
            var visit = await LoadVisitAsync(deviceId, visitId, ct);

            // Index zählt die sichtbaren Darts; alles dahinter rückt auf.
            var visible = visit.Detections.Where(d => d.IsEffective).OrderBy(d => d.Order).ToList();
            var order = request.Index is { } index && index < visible.Count
                ? visible[index].Order
                : visit.Detections.Select(d => d.Order + 1).DefaultIfEmpty(0).Max();
            foreach (var later in visit.Detections.Where(d => d.Order >= order))
            {
                later.Order++;
            }

            visit.Detections.Add(new DartDetectionEntity
            {
                Visit = visit,
                ThrowId = Guid.NewGuid(),
                Order = order,
                Segment = dart.Segment,
                Multiplier = dart.Multiplier,
                PositionXMm = request.PositionXMm,
                PositionYMm = request.PositionYMm,
                CorrectedAt = Now
            });
            return await SaveAndProcessAsync(device, visit, ct);
        }

        public async Task<CurrentVisitDto> ConfirmAsync(long deviceId, long visitId, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            var visit = await LoadVisitAsync(deviceId, visitId, ct);
            if (!IsCorrectable(visit))
            {
                throw new DeviceException(DeviceErrorTypeEnum.VisitLocked, "Die Aufnahme ist schon bestätigt.");
            }

            // Wie „stimmt“ je Dart: Das Feld geht als geprüft an die App zurück (Ground Truth). Verspätete Darts bleiben außen vor.
            foreach (var detection in visit.Detections.Where(d => d.IsEffective && d.CorrectedAt == null))
            {
                detection.CorrectedAt = Now;
            }

            return await SaveAndProcessAsync(device, visit, ct);
        }

        public async Task<CurrentVisitDto> CloseAsync(long deviceId, long visitId, CancellationToken ct = default)
        {
            var device = await LoadDeviceAsync(deviceId, ct);
            var visit = await LoadVisitAsync(deviceId, visitId, ct);
            visit.PulledAt ??= Now;
            return await SaveAndProcessAsync(device, visit, ct);
        }

        // ------------------------------------------------------------------ Kern: Spiel an die Aufnahmen angleichen

        private async Task<CurrentVisitDto> SaveAndProcessAsync(InputDeviceEntity device, BoardVisitEntity visit, CancellationToken ct)
        {
            visit.Version++;
            await ProcessAsync(device, ct);
            return await GetCurrentAsync(device, ct);
        }

        /// <summary>Der Reihe nach: Eine Aufnahme kommt erst dran, wenn die vorige abgeschlossen ist.</summary>
        private async Task ProcessAsync(InputDeviceEntity device, CancellationToken ct)
        {
            foreach (var visit in await _unitOfWork.BoardVisits.GetUnfinishedAsync(device.Id, ct))
            {
                visit.Version++;
                await ApplyAsync(device, visit, ct);
                if (visit.Status != BoardVisitStatusEnum.Closed)
                {
                    break;
                }
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(device.Id, ct);
        }

        private async Task ApplyAsync(InputDeviceEntity device, BoardVisitEntity visit, CancellationToken ct)
        {
            var isPulled = visit.PulledAt != null;
            var darts = visit.Detections.Where(d => d.IsEffective).OrderBy(d => d.Order).ToList();
            foreach (var detection in visit.Detections.Where(d => !d.IsEffective))
            {
                detection.BookedThrowId = null;
                detection.Outcome = !detection.IsRemoved ? DetectionOutcomeEnum.Late
                    : detection.Outcome == DetectionOutcomeEnum.Extra ? DetectionOutcomeEnum.Extra
                    : DetectionOutcomeEnum.Removed;
            }

            var actor = GameActor.Device(device.Id);
            try
            {
                if (visit.GameId == null)
                {
                    if (darts.Count == 0)
                    {
                        // Nur verspätete oder entfernte Darts: Es ist nicht klar, zu wem sie gehören.
                        visit.Status = isPulled ? BoardVisitStatusEnum.Closed : BoardVisitStatusEnum.Open;
                        return;
                    }

                    var start = device.ActiveGameId is { } activeId ? await _games.GetTurnStartAsync(actor, activeId, ct) : null;
                    if (start == null)
                    {
                        Discard(visit);
                        return;
                    }

                    if (start.IsBotTurn)
                    {
                        return; // zu früh geworfen, auch wenn schon gezogen: zählt, sobald der Bot fertig ist (ResumeAsync)
                    }

                    visit.GameId = device.ActiveGameId;
                    visit.ParticipantId = start.ParticipantId;
                    visit.AfterSequence = start.AfterSequence;
                    visit.Review = start.Review;
                }

                // Gebucht wird erst nach der Prüfung; bis dahin zählt der Zug vorläufig wie vor dem Ziehen.
                var inReview = isPulled && darts.Any(d => NeedsReview(visit, d));

                var command = new SetTurnCommand(
                    visit.ParticipantId!.Value,
                    visit.AfterSequence,
                    darts.Select(d => new TurnDart(d.ThrowId, new Dart(d.Segment, d.Multiplier))).ToList(),
                    Confirm: isPulled && !inReview);
                var turn = await _games.SetTurnAsync(actor, visit.GameId!.Value, command, ct);

                for (var i = 0; i < darts.Count; i++)
                {
                    darts[i].BookedThrowId = i < turn.Booked.Count ? turn.Booked[i].ThrowId : null;
                    darts[i].Outcome = i < turn.Booked.Count ? DetectionOutcomeEnum.Counted
                        : i == turn.Booked.Count && turn.IsWinPending ? DetectionOutcomeEnum.WinPending
                        : DetectionOutcomeEnum.Extra;
                }

                visit.MissingDarts = turn.MissingDarts;
                visit.Status = !isPulled ? BoardVisitStatusEnum.Open
                    : inReview ? BoardVisitStatusEnum.AwaitingReview
                    // Alles als „kein Dart“ markiert: Es gab keine Aufnahme, also auch keine Nachfrage.
                    : turn.MissingDarts == 0 || (darts.Count == 0 && visit.Detections.All(d => d.IsRemoved)) ? BoardVisitStatusEnum.Closed
                    : BoardVisitStatusEnum.AwaitingDarts;
            }
            catch (GameException)
            {
                // Spiel beendet, Spieler abgemeldet oder Stand passt nicht mehr: Die Kamera darf das Board nie blockieren.
                Discard(visit);
            }
        }

        /// <summary>Aufnahme ohne Bestätigung beenden. Bereits gezählte Darts bleiben und lassen sich normal zurücknehmen.</summary>
        private void Discard(BoardVisitEntity visit)
        {
            visit.Version++;
            visit.PulledAt ??= Now;
            visit.Status = BoardVisitStatusEnum.Closed;
            foreach (var detection in visit.Detections.Where(d => d.Outcome is DetectionOutcomeEnum.Held or DetectionOutcomeEnum.WinPending))
            {
                detection.Outcome = DetectionOutcomeEnum.Ignored;
            }
        }

        private async Task PullAllAsync(long deviceId, CancellationToken ct)
        {
            foreach (var visit in await _unitOfWork.BoardVisits.GetUnfinishedAsync(deviceId, ct))
            {
                if (visit.PulledAt == null)
                {
                    visit.PulledAt = Now;
                    visit.Version++;
                }
            }
        }

        // ------------------------------------------------------------------ Hilfen

        private static DeviceException NotRegistered(string message) => new(DeviceErrorTypeEnum.InvalidDeviceToken, message);

        private async Task<InputDeviceEntity> LoadDeviceAsync(long deviceId, CancellationToken ct)
        {
            var device = await _unitOfWork.InputDevices.GetByIdAsync(deviceId, ct);
            return device is { IsBlocked: false } ? device : throw NotRegistered("Dieses Gerät ist nicht (mehr) registriert.");
        }

        private async Task<InputDeviceEntity> LoadSensorDeviceAsync(long sensorId, CancellationToken ct)
        {
            var sensor = await _unitOfWork.BoardSensors.GetWithDeviceAsync(sensorId, ct);
            return sensor is { Device.IsBlocked: false } ? sensor.Device : throw NotRegistered("Diese Kamera ist nicht (mehr) mit einem Board gekoppelt.");
        }

        private async Task<BoardVisitEntity> LoadVisitAsync(long deviceId, long visitId, CancellationToken ct)
            => (await _unitOfWork.BoardVisits.GetUnfinishedAsync(deviceId, ct)).FirstOrDefault(v => v.Id == visitId)
               ?? throw new DeviceException(DeviceErrorTypeEnum.VisitLocked, "Diese Aufnahme ist schon abgeschlossen.");

        private async Task<DartDetectionEntity> LoadCorrectableAsync(long deviceId, long detectionId, CancellationToken ct)
        {
            var detection = await _unitOfWork.BoardVisits.GetDetectionAsync(detectionId, ct);
            if (detection == null || detection.Visit.DeviceId != deviceId)
            {
                throw new DeviceException(DeviceErrorTypeEnum.DeviceNotFound, "Dart nicht gefunden.");
            }

            return IsCorrectable(detection.Visit)
                ? detection
                : throw new DeviceException(DeviceErrorTypeEnum.VisitLocked, "Die Darts sind gezogen – die Aufnahme ist bestätigt.");
        }

        /// <summary>Solange die Darts stecken oder die Prüfung nach dem Ziehen läuft.</summary>
        private static bool IsCorrectable(BoardVisitEntity visit)
            => visit.PulledAt == null || visit.Status == BoardVisitStatusEnum.AwaitingReview;

        /// <summary>Erkannter Dart, der laut Prüfstufe noch am Board bestätigt werden muss. Nachträge sind schon geprüft.</summary>
        private static bool NeedsReview(BoardVisitEntity visit, DartDetectionEntity detection)
            => detection.IsEffective && detection.CorrectedAt == null && detection.DetectedSegment != null
               && visit.Review switch
               {
                   DetectionReviewEnum.All => true,
                   DetectionReviewEnum.Estimated => detection.IsEstimated,
                   _ => false
               };

        private static Dart ToDart(int? segment, int? multiplier)
        {
            var dart = new Dart(segment ?? -1, segment == 0 ? 1 : multiplier ?? 1);
            return dart.IsValid ? dart : throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, "Dieses Feld gibt es nicht.");
        }

        private async Task<CurrentVisitDto> GetCurrentAsync(InputDeviceEntity device, CancellationToken ct)
        {
            var visits = await _unitOfWork.BoardVisits.GetUnfinishedAsync(device.Id, ct);
            return new CurrentVisitDto
            {
                ActiveGameId = device.ActiveGameId,
                Visit = visits.Count == 0 ? null : ToDto(visits[0]),
                WaitingDarts = visits.Skip(1).Sum(v => v.Detections.Count(d => d.IsEffective))
            };
        }

        private static VisitDto ToDto(BoardVisitEntity visit) => new()
        {
            VisitId = visit.Id,
            Status = visit.Status,
            GameId = visit.GameId,
            ParticipantId = visit.ParticipantId,
            MissingDarts = visit.MissingDarts,
            CanCorrect = IsCorrectable(visit),
            Darts = visit.Detections.OrderBy(d => d.Order).Select(d => new VisitDartDto
            {
                DetectionId = d.Id,
                Segment = d.Segment,
                Multiplier = d.Multiplier,
                Label = new Dart(d.Segment, d.Multiplier).ToString(),
                IsEstimated = d.IsEstimated && d.CorrectedAt == null,
                IsManual = d.DetectedSegment == null,
                NeedsReview = NeedsReview(visit, d),
                Outcome = d.Outcome,
                PositionXMm = d.PositionXMm,
                PositionYMm = d.PositionYMm
            }).ToList()
        };

        private async Task NotifyDeviceAsync(long deviceId, CancellationToken ct)
        {
            try
            {
                await _notifier.DeviceChangedAsync(deviceId, ct);
            }
            catch
            {
                // "best effort"
            }
        }
    }
}
