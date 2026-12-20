using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Enums;
using Shared.Models.Internal;
using Shared.Models.Internal.Auth;
using Shared.Models.Internal.Game;
using Shared.Models.Internal.Admin;
using Shared.Models.Internal.Profile;
using Shared.Models.Internal.Online;
using Shared.Models.Internal.Bot;
using Shared.Models.Internal.Device;

namespace Service.Api
{
    [ApiController]
    [Route("api/[controller]/[action]")]
    public abstract class ApiControllerBase : ControllerBase
    {
        /// <summary>Gemeinsame Rate-Limit-Policy für Auth- und Account-Endpunkte.</summary>
        public const string AuthRateLimitPolicy = "auth";

        /// <summary>Id des angemeldeten Benutzers aus dem "sub"-Claim, sonst null.</summary>
        protected long? CurrentUserId
            => long.TryParse(User.FindFirst(AuthClaimTypes.UserId)?.Value, out var id) ? id : null;

        /// <summary>Id des angemeldeten Eingabegeräts aus dem "device_id"-Claim, sonst null.</summary>
        protected long? CurrentDeviceId
            => long.TryParse(User.FindFirst(AuthClaimTypes.DeviceId)?.Value, out var id) ? id : null;

        /// <summary>Id der angemeldeten Kamera aus dem "sensor_id"-Claim, sonst null.</summary>
        protected long? CurrentSensorId
            => long.TryParse(User.FindFirst(AuthClaimTypes.SensorId)?.Value, out var id) ? id : null;

        /// <summary>Handelnder: Benutzer oder Eingabegerät; null ohne Anmeldung.</summary>
        protected GameActor? CurrentActor
            => CurrentUserId is { } userId ? GameActor.User(userId)
                : CurrentDeviceId is { } deviceId ? GameActor.Device(deviceId)
                : null;

        /// <summary>Nur für angemeldete Eingabegeräte, sonst 401.</summary>
        protected Task<IActionResult> WithDevice(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentDeviceId is { } deviceId
                ? action(deviceId)
                : Task.FromResult<IActionResult>(Unauthorized()));

        /// <summary>Nur für angemeldete Kameras, sonst 401.</summary>
        protected Task<IActionResult> WithSensor(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentSensorId is { } sensorId
                ? action(sensorId)
                : Task.FromResult<IActionResult>(Unauthorized()));

        /// <summary>Führt die Aktion aus und übersetzt fachliche Fehler in ProblemDetails.</summary>
        protected async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (AuthException ex)
            {
                var status = ex.ErrorType switch
                {
                    AuthErrorTypeEnum.UserAlreadyExists => StatusCodes.Status409Conflict,
                    AuthErrorTypeEnum.UserNotFound => StatusCodes.Status404NotFound,
                    AuthErrorTypeEnum.AccountNotActivated => StatusCodes.Status403Forbidden,
                    AuthErrorTypeEnum.InvalidActivationToken => StatusCodes.Status400BadRequest,
                    AuthErrorTypeEnum.InvalidCurrentPassword => StatusCodes.Status400BadRequest,
                    AuthErrorTypeEnum.InvalidPasswordResetToken => StatusCodes.Status400BadRequest,
                    _ => StatusCodes.Status401Unauthorized
                };

                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (GameException ex)
            {
                var status = ex.ErrorType switch
                {
                    GameErrorTypeEnum.GameNotFound => StatusCodes.Status404NotFound,
                    GameErrorTypeEnum.NotBotTurn => StatusCodes.Status409Conflict,
                    GameErrorTypeEnum.NotAllowed => StatusCodes.Status403Forbidden,
                    GameErrorTypeEnum.GameOver => StatusCodes.Status409Conflict,
                    GameErrorTypeEnum.VisitOpen => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest
                };

                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (OnlineException ex)
            {
                var status = ex.ErrorType switch
                {
                    OnlineErrorTypeEnum.MatchNotFound => StatusCodes.Status404NotFound,
                    OnlineErrorTypeEnum.InvitationNotFound => StatusCodes.Status404NotFound,
                    OnlineErrorTypeEnum.UserNotFound => StatusCodes.Status404NotFound,
                    OnlineErrorTypeEnum.MatchNotOpen => StatusCodes.Status409Conflict,
                    OnlineErrorTypeEnum.NotAllowed => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest
                };
                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (BotException ex)
            {
                var status = ex.ErrorType switch
                {
                    BotErrorTypeEnum.BotNotFound => StatusCodes.Status404NotFound,
                    BotErrorTypeEnum.LimitReached => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest
                };
                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (DeviceException ex)
            {
                var status = ex.ErrorType switch
                {
                    DeviceErrorTypeEnum.DeviceNotFound => StatusCodes.Status404NotFound,
                    DeviceErrorTypeEnum.InvalidDeviceToken => StatusCodes.Status401Unauthorized,
                    DeviceErrorTypeEnum.InvalidPairingCode => StatusCodes.Status400BadRequest,
                    DeviceErrorTypeEnum.VisitLocked => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest
                };
                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (ConcurrencyConflictException)
            {
                return Problem(detail: "Der Stand hat sich gerade geändert. Bitte erneut versuchen.", statusCode: StatusCodes.Status409Conflict);
            }
            catch (AdminException ex)
            {
                var status = ex.ErrorType switch
                {
                    AdminErrorTypeEnum.UserNotFound => StatusCodes.Status404NotFound,
                    AdminErrorTypeEnum.CannotModifySelf => StatusCodes.Status409Conflict,
                    AdminErrorTypeEnum.LastAdmin => StatusCodes.Status409Conflict,
                    _ => StatusCodes.Status400BadRequest
                };

                return Problem(detail: ex.Message, statusCode: status);
            }
            catch (ProfileException ex)
            {
                var status = ex.ErrorType switch
                {
                    ProfileErrorTypeEnum.ProfileNotFound => StatusCodes.Status404NotFound,
                    ProfileErrorTypeEnum.ImageTooLarge => StatusCodes.Status413PayloadTooLarge,
                    _ => StatusCodes.Status400BadRequest
                };

                return Problem(detail: ex.Message, statusCode: status);
            }
        }
    }
}
