using Logic.Shared.Security;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Auth;
using Shared.Interfaces.Logic.Devices;
using Shared.Interfaces.Services;
using Shared.Models.Entities.Device;
using Shared.Models.External.Device;
using Shared.Models.Internal.Device;

namespace Logic.Devices
{
    public class DeviceLogic : IDeviceLogic
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITokenService _tokens;
        private readonly IGameNotifier _notifier;
        private readonly TimeProvider _time;
        private readonly DeviceSettings _settings;

        public DeviceLogic(IUnitOfWork unitOfWork, ITokenService tokens, IGameNotifier notifier, TimeProvider time, IOptions<DeviceSettings> settings)
        {
            _settings = settings.Value;
            _unitOfWork = unitOfWork;
            _tokens = tokens;
            _notifier = notifier;
            _time = time;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;
        private DateTime ActiveSince => Now - DeviceRules.SessionIdleTimeout;

        // ------------------------------------------------------------------ Mitglied: Geräte verwalten

        public async Task<RegisterDeviceResponse> RegisterAsync(long userId, RegisterDeviceRequest request, CancellationToken ct = default)
        {
            var name = request.Name.Trim();
            if (name.Length < 2)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, "Der Name ist zu kurz.");
            }

            if ((await _unitOfWork.InputDevices.GetOwnedAsync(userId, ct)).Count >= DeviceRules.MaxDevicesPerOwner)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, $"Du hast bereits {DeviceRules.MaxDevicesPerOwner} Geräte. Lösche zuerst ein altes.");
            }

            var token = SecureToken.Create(48);
            var device = new InputDeviceEntity { Name = name, OwnerUserId = userId, TokenHash = SecureToken.Hash(token), LastSeenAt = Now };

            await _unitOfWork.InputDevices.AddAsync(device, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return new RegisterDeviceResponse { DeviceId = device.Id, Name = device.Name, DeviceToken = token };
        }

        public async Task<IReadOnlyList<InputDeviceDto>> GetOwnedAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.InputDevices.GetOwnedAsync(userId, ct)).Select(ToDto).ToList();

        public async Task<InputDeviceDto> RenameAsync(long userId, long deviceId, string name, CancellationToken ct = default)
        {
            var device = await LoadOwnedAsync(userId, deviceId, ct);
            device.Name = name.Trim().Length >= 2 ? name.Trim() : throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, "Der Name ist zu kurz.");
            await _unitOfWork.SaveChangesAsync(ct);
            return ToDto(device);
        }

        public async Task<InputDeviceDto> SetBlockedAsync(long userId, long deviceId, bool blocked, CancellationToken ct = default)
        {
            var device = await LoadOwnedAsync(userId, deviceId, ct);
            device.IsBlocked = blocked;
            if (blocked)
            {
                EndAllSessions(device);
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(device.Id, ct);
            return ToDto(device);
        }

        public async Task DeleteAsync(long userId, long deviceId, CancellationToken ct = default)
        {
            var device = await LoadOwnedAsync(userId, deviceId, ct);
            _unitOfWork.InputDevices.Remove(device);
            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(deviceId, ct);
        }

        // ------------------------------------------------------------------ Mitglied: verbinden

        public async Task<DeviceSessionDto> PairAsync(long userId, string code, CancellationToken ct = default)
        {
            var pairing = await _unitOfWork.InputDevices.GetPairingCodeAsync(SecureToken.Hash(code.Trim()), ct);
            if (pairing == null || pairing.UsedAt != null || pairing.ExpiresAt <= Now || pairing.Device.IsBlocked)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidPairingCode, "Der Code ist abgelaufen. Scanne den aktuellen QR-Code am Gerät.");
            }

            pairing.UsedAt = Now;

            // Bereits verbunden? Dann nur auffrischen statt doppelt anlegen.
            var sessions = await _unitOfWork.InputDevices.GetActiveSessionsAsync(pairing.DeviceId, ActiveSince, ct);
            var session = sessions.FirstOrDefault(s => s.UserId == userId);
            if (session == null)
            {
                var user = await _unitOfWork.Users.GetByIdAsync(userId, ct)
                           ?? throw new DeviceException(DeviceErrorTypeEnum.InvalidSetup, "Benutzer nicht gefunden.");
                session = new InputDeviceSessionEntity { DeviceId = pairing.DeviceId, Device = pairing.Device, UserId = userId, User = user, StartedAt = Now };
                await _unitOfWork.InputDevices.AddSessionAsync(session, ct);
            }

            session.LastActivityAt = Now;
            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(pairing.DeviceId, ct);

            return ToDto(session, pairing.Device.Name);
        }

        public async Task<IReadOnlyList<DeviceSessionDto>> GetMySessionsAsync(long userId, CancellationToken ct = default)
            => (await _unitOfWork.InputDevices.GetActiveSessionsForUserAsync(userId, ActiveSince, ct))
                .Select(s => ToDto(s, s.Device.Name))
                .ToList();

        public async Task LeaveAsync(long userId, long deviceId, CancellationToken ct = default)
        {
            var sessions = await _unitOfWork.InputDevices.GetActiveSessionsAsync(deviceId, ActiveSince, ct);
            foreach (var session in sessions.Where(s => s.UserId == userId))
            {
                session.EndedAt = Now;
            }

            await _unitOfWork.SaveChangesAsync(ct);
            await NotifyDeviceAsync(deviceId, ct);
        }

        // ------------------------------------------------------------------ Gerät

        public async Task<DeviceAuthResponse> AuthenticateAsync(string deviceToken, CancellationToken ct = default)
        {
            var device = await _unitOfWork.InputDevices.GetByTokenHashAsync(SecureToken.Hash(deviceToken.Trim()), ct);
            if (device == null || device.IsBlocked)
            {
                throw new DeviceException(DeviceErrorTypeEnum.InvalidDeviceToken, "Dieses Gerät ist nicht (mehr) registriert.");
            }

            device.LastSeenAt = Now;
            await _unitOfWork.SaveChangesAsync(ct);

            var access = _tokens.CreateDeviceAccessToken(device.Id, device.Name);
            return new DeviceAuthResponse { AccessToken = access.Token, AccessTokenExpiresAt = access.ExpiresAt, DeviceId = device.Id, Name = device.Name };
        }

        public async Task<PairingCodeDto> CreatePairingCodeAsync(long deviceId, CancellationToken ct = default)
        {
            var device = await LoadActiveDeviceAsync(deviceId, ct);

            // Kurz genug zum Abtippen, falls die Kamera streikt; durch Ablauf und Einmaligkeit trotzdem sicher.
            var code = SecureToken.Create(9);
            var expiresAt = Now.Add(DeviceRules.PairingCodeLifetime);
            await _unitOfWork.InputDevices.AddPairingCodeAsync(
                new DevicePairingCodeEntity { DeviceId = device.Id, CodeHash = SecureToken.Hash(code), ExpiresAt = expiresAt }, ct);
            device.LastSeenAt = Now;
            await _unitOfWork.SaveChangesAsync(ct);

            return new PairingCodeDto { Code = code, ExpiresAt = expiresAt, PairUrl = BuildPairUrl(code) };
        }

        private string? BuildPairUrl(string code)
        {
            var template = _settings.PairingUrl?.Trim();
            return string.IsNullOrEmpty(template)
                ? null
                : template.Replace("{code}", Uri.EscapeDataString(code), StringComparison.Ordinal);
        }

        public async Task<IReadOnlyList<DeviceSessionDto>> GetPlayersAsync(long deviceId, CancellationToken ct = default)
        {
            var device = await LoadActiveDeviceAsync(deviceId, ct);
            return (await _unitOfWork.InputDevices.GetActiveSessionsAsync(deviceId, ActiveSince, ct))
                .Select(s => ToDto(s, device.Name))
                .ToList();
        }

        public async Task EndSessionAsync(long deviceId, long userId, CancellationToken ct = default)
        {
            await LoadActiveDeviceAsync(deviceId, ct);
            await LeaveAsync(userId, deviceId, ct);
        }

        // ------------------------------------------------------------------ Hilfen

        private async Task<InputDeviceEntity> LoadOwnedAsync(long userId, long deviceId, CancellationToken ct)
        {
            var device = await _unitOfWork.InputDevices.GetWithSessionsAsync(deviceId, ct);
            return device != null && device.OwnerUserId == userId
                ? device
                : throw new DeviceException(DeviceErrorTypeEnum.DeviceNotFound, "Gerät nicht gefunden.");
        }

        private async Task<InputDeviceEntity> LoadActiveDeviceAsync(long deviceId, CancellationToken ct)
        {
            var device = await _unitOfWork.InputDevices.GetByIdAsync(deviceId, ct);
            return device != null && !device.IsBlocked
                ? device
                : throw new DeviceException(DeviceErrorTypeEnum.InvalidDeviceToken, "Dieses Gerät ist nicht (mehr) registriert.");
        }

        private void EndAllSessions(InputDeviceEntity device)
        {
            foreach (var session in device.Sessions.Where(s => s.EndedAt == null))
            {
                session.EndedAt = Now;
            }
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

        private InputDeviceDto ToDto(InputDeviceEntity d) => new()
        {
            DeviceId = d.Id,
            Name = d.Name,
            IsBlocked = d.IsBlocked,
            CreatedAt = d.CreatedAt,
            LastSeenAt = d.LastSeenAt,
            ActivePlayers = d.Sessions.Count(s => s.IsActiveAt(Now, DeviceRules.SessionIdleTimeout))
        };

        private static DeviceSessionDto ToDto(InputDeviceSessionEntity s, string deviceName) => new()
        {
            DeviceId = s.DeviceId,
            DeviceName = deviceName,
            UserId = s.UserId,
            Username = s.User?.Username ?? $"Spieler {s.UserId}",
            StartedAt = s.StartedAt,
            LastActivityAt = s.LastActivityAt
        };
    }
}
