using Logic.Shared.Security;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Auth;
using Shared.Interfaces.Logic.Devices;
using Shared.Interfaces.Logic.Game;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.External.Device;
using Shared.Models.External.Game;
using Shared.Models.Internal;
using Shared.Models.Internal.Device;
using Shared.Models.Internal.Game;

namespace Logic.Devices
{
    public class SensorLogic : ISensorLogic
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITokenService _tokens;
        private readonly ISensorStatusTracker _tracker;
        private readonly IGameNotifier _notifier;
        private readonly IGameLogic _games;
        private readonly IAnnouncementSignal _announcements;
        private readonly TimeProvider _time;
        private readonly DeviceSettings _settings;

        public SensorLogic(
            IUnitOfWork unitOfWork,
            ITokenService tokens,
            ISensorStatusTracker tracker,
            IGameNotifier notifier,
            IGameLogic games,
            IAnnouncementSignal announcements,
            TimeProvider time,
            IOptions<DeviceSettings> settings)
        {
            _unitOfWork = unitOfWork;
            _tokens = tokens;
            _tracker = tracker;
            _notifier = notifier;
            _games = games;
            _announcements = announcements;
            _time = time;
            _settings = settings.Value;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        // ------------------------------------------------------------------ Board

        public async Task<PairingCodeDto> CreatePairingCodeAsync(long deviceId, CancellationToken ct = default)
        {
            await EnsureActiveDeviceAsync(deviceId, ct);

            var code = SecureToken.Create(18);
            var expiresAt = Now.Add(SensorRules.PairingCodeLifetime);
            await _unitOfWork.BoardSensors.AddPairingCodeAsync(
                new SensorPairingCodeEntity { DeviceId = deviceId, CodeHash = SecureToken.Hash(code), ExpiresAt = expiresAt }, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return new PairingCodeDto { Code = code, ExpiresAt = expiresAt, PairUrl = BuildPairUrl(code) };
        }

        public async Task<SensorStatusDto> GetStatusAsync(long deviceId, CancellationToken ct = default)
        {
            await EnsureActiveDeviceAsync(deviceId, ct);

            var sensor = await _unitOfWork.BoardSensors.GetByDeviceAsync(deviceId, ct);
            if (sensor == null)
            {
                return new SensorStatusDto();
            }

            var live = _tracker.Get(sensor.Id);
            var online = live?.IsOnlineAt(Now) == true;
            return new SensorStatusDto
            {
                IsPaired = true,
                SensorId = sensor.Id,
                Name = sensor.Name,
                IsOnline = online,
                State = online ? live!.State : null,
                Problem = online ? live!.Problem : null,
                LastSeenAt = live?.SeenAt ?? sensor.LastSeenAt
            };
        }

        public async Task RemoveAsync(long deviceId, CancellationToken ct = default)
        {
            await EnsureActiveDeviceAsync(deviceId, ct);

            var sensor = await _unitOfWork.BoardSensors.GetByDeviceAsync(deviceId, ct);
            if (sensor == null)
            {
                return;
            }

            _unitOfWork.BoardSensors.Remove(sensor);
            await _unitOfWork.SaveChangesAsync(ct);
            _tracker.Remove(sensor.Id);
            await NotifyDeviceAsync(deviceId, ct);
        }

        public async Task ReportEmptyBoardAsync(long deviceId, CancellationToken ct = default)
        {
            await EnsureActiveDeviceAsync(deviceId, ct);

            var sensor = await _unitOfWork.BoardSensors.GetByDeviceAsync(deviceId, ct);
            if (sensor != null)
            {
                _tracker.RequestEmptyBoard(sensor.Id);
            }
        }

        // ------------------------------------------------------------------ Kamera

        public async Task<ClaimSensorResponse> ClaimAsync(ClaimSensorRequest request, CancellationToken ct = default)
        {
            var name = request.Name.Trim();
            if (name.Length < 2)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, "Der Name ist zu kurz.");
            }

            var pairing = await _unitOfWork.BoardSensors.GetPairingCodeAsync(SecureToken.Hash(request.Code.Trim()), ct);
            if (pairing == null || pairing.UsedAt != null || pairing.ExpiresAt <= Now || pairing.Device.IsBlocked)
            {
                throw InvalidCode();
            }

            pairing.UsedAt = Now;

            // Neuer Datensatz statt Update: Zugangstokens der alten Kamera tragen deren Id und laufen damit ins Leere.
            var previous = await _unitOfWork.BoardSensors.GetByDeviceAsync(pairing.DeviceId, ct);
            if (previous != null)
            {
                _unitOfWork.BoardSensors.Remove(previous);
            }

            var token = SecureToken.Create(48);
            var sensor = new BoardSensorEntity { DeviceId = pairing.DeviceId, Name = name, TokenHash = SecureToken.Hash(token), LastSeenAt = Now };
            await _unitOfWork.BoardSensors.AddAsync(sensor, ct);

            try
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                // Zwei Kameras lösen gleichzeitig ein: Der eindeutige Index je Board lässt nur eine zu.
                throw InvalidCode();
            }

            if (previous != null)
            {
                _tracker.Remove(previous.Id);
            }

            await NotifyDeviceAsync(pairing.DeviceId, ct);
            return new ClaimSensorResponse { SensorId = sensor.Id, SensorToken = token, DeviceName = pairing.Device.Name };
        }

        public async Task<SensorAuthResponse> AuthenticateAsync(string sensorToken, CancellationToken ct = default)
        {
            var sensor = EnsureActive(await _unitOfWork.BoardSensors.GetByTokenHashAsync(SecureToken.Hash(sensorToken.Trim()), ct));

            sensor.LastSeenAt = Now;
            await _unitOfWork.SaveChangesAsync(ct);

            var access = _tokens.CreateSensorAccessToken(sensor.Id, sensor.Name);
            return new SensorAuthResponse { AccessToken = access.Token, AccessTokenExpiresAt = access.ExpiresAt, DeviceName = sensor.Device.Name };
        }

        public async Task<SensorHeartbeatResponse> HeartbeatAsync(long sensorId, SensorHeartbeatRequest request, CancellationToken ct = default)
        {
            var sensor = EnsureActive(await _unitOfWork.BoardSensors.GetWithDeviceAsync(sensorId, ct));

            var problem = string.IsNullOrWhiteSpace(request.Problem) ? null : request.Problem.Trim();
            if (_tracker.Report(sensor.Id, request.State ?? SensorStateEnum.Starting, problem))
            {
                await NotifyDeviceAsync(sensor.DeviceId, ct);
            }

            var response = new SensorHeartbeatResponse { DeviceName = sensor.Device.Name, IsGameOpen = sensor.Device.ActiveGameId != null, EmptyBoardRequest = _tracker.GetEmptyBoardRequest(sensor.Id) };
            if (request.WantsCorrections)
            {
                await AddCorrectionsAsync(response, sensor.DeviceId, request.CorrectionsCursor, ct);
            }

            return response;
        }

        public async Task<AnnouncementsDto> WaitForAnnouncementsAsync(long sensorId, long? gameId, int after, CancellationToken ct = default)
        {
            var target = await LoadTargetAsync(sensorId, ct);
            var timeout = Task.Delay(AnnouncementRules.LongPoll, _time, ct);
            while (true)
            {
                var next = _announcements.Next(target.DeviceId);
                target = await LoadTargetAsync(sensorId, ct);
                var result = await ReadAnnouncementsAsync(target, gameId, after, ct);
                if (result.GameId != gameId || result.Items.Count > 0 || timeout.IsCompleted)
                {
                    return result;
                }

                after = result.Cursor;
                await Task.WhenAny(next, timeout);
                ct.ThrowIfCancellationRequested();
            }
        }

        public async Task<SensorGameResponse> WaitForGameAsync(long sensorId, long? gameId, long? version, CancellationToken ct = default)
        {
            var target = await LoadTargetAsync(sensorId, ct);
            var timeout = Task.Delay(AnnouncementRules.LongPoll, _time, ct);
            while (true)
            {
                var next = _announcements.Next(target.DeviceId);
                target = await LoadTargetAsync(sensorId, ct);
                // Ein gelöschtes Spiel (keine Version) gilt als geschlossen, sonst fragte die App pausenlos nach.
                // Beim Warten nur die Version lesen: Ein einmal geladenes Spiel bliebe in dieser Anfrage auf dem alten Stand.
                var current = target.ActiveGameId is { } activeId ? await _unitOfWork.Games.GetVersionAsync(activeId, ct) : null;
                if ((current == null ? null : target.ActiveGameId) != gameId || current != version || timeout.IsCompleted)
                {
                    return await ReadGameAsync(target, ct);
                }

                await Task.WhenAny(next, timeout);
                ct.ThrowIfCancellationRequested();
            }
        }

        private async Task<SensorGameResponse> ReadGameAsync(SensorTarget target, CancellationToken ct)
        {
            if (target.ActiveGameId is not { } activeId)
            {
                return new SensorGameResponse();
            }

            try
            {
                return new SensorGameResponse { Game = SensorGameMapper.Map(await _games.GetStateAsync(GameActor.Device(target.DeviceId), activeId, ct)) };
            }
            catch (GameException)
            {
                return new SensorGameResponse(); // Spiel gelöscht
            }
        }

        private async Task<SensorTarget> LoadTargetAsync(long sensorId, CancellationToken ct)
            => await _unitOfWork.BoardSensors.GetTargetAsync(sensorId, ct) ?? throw NotPaired();

        private async Task<AnnouncementsDto> ReadAnnouncementsAsync(SensorTarget target, long? gameId, int after, CancellationToken ct)
        {
            if (target.ActiveGameId is not { } activeId)
            {
                return new AnnouncementsDto();
            }

            try
            {
                return await _games.GetAnnouncementsAsync(
                    GameActor.Device(target.DeviceId), activeId, activeId == gameId ? after : 0, GameInputModeEnum.Automatic, ct);
            }
            catch (GameException)
            {
                return new AnnouncementsDto(); // Spiel gelöscht
            }
        }

        /// <summary>Korrekturen seit der letzten Meldung. Ohne Cursor nur der Startpunkt: Ältere gehören zu einer früheren Sitzung.</summary>
        private async Task AddCorrectionsAsync(SensorHeartbeatResponse response, long deviceId, DateTime? cursor, CancellationToken ct)
        {
            if (cursor is not { } after)
            {
                response.CorrectionsCursor = Now;
                return;
            }

            var corrections = await _unitOfWork.BoardVisits.GetCorrectionsAsync(deviceId, after, SensorRules.MaxCorrections, ct);
            response.CorrectionsCursor = corrections.Count == 0 ? after : corrections[^1].CorrectedAt;
            response.Corrections = corrections
                .Select(d => new SensorCorrectionDto
                {
                    ThrowId = d.ThrowId, Segment = d.Segment, Multiplier = d.Multiplier, IsRemoved = d.IsRemoved,
                    PositionXMm = d.PositionXMm, PositionYMm = d.PositionYMm
                })
                .ToList();
        }

        // ------------------------------------------------------------------ Hilfen

        private async Task EnsureActiveDeviceAsync(long deviceId, CancellationToken ct)
        {
            var device = await _unitOfWork.InputDevices.GetByIdAsync(deviceId, ct);
            if (device == null || device.IsBlocked)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidDeviceToken, "Dieses Gerät ist nicht (mehr) registriert.");
            }
        }

        private static BoardSensorEntity EnsureActive(BoardSensorEntity? sensor)
            => sensor != null && !sensor.Device.IsBlocked
                ? sensor
                : throw NotPaired();

        private static DeviceException NotPaired()
            => new(DeviceErrorTypeEnum.InvalidDeviceToken, "Diese Kamera ist nicht (mehr) mit einem Board gekoppelt.");

        private static DeviceException InvalidCode()
            => new(DeviceErrorTypeEnum.InvalidPairingCode, "Der Code ist abgelaufen. Scanne den aktuellen QR-Code am Board.");

        private string? BuildPairUrl(string code)
        {
            var template = _settings.SensorPairingUrl?.Trim();
            return string.IsNullOrEmpty(template)
                ? null
                : template.Replace("{code}", Uri.EscapeDataString(code), StringComparison.Ordinal);
        }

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
