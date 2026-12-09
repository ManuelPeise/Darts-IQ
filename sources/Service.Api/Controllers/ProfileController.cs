using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Interfaces.Logic.Administration;
using Shared.Models.External.Profile;

namespace Service.Api.Controllers
{
    [Authorize]
    public class ProfileController : ApiControllerBase
    {
        /// <summary>Obergrenze für den Request (Bild + Multipart-Overhead). Die fachliche Grenze prüft die Logik.</summary>
        private const long MaxUploadRequestBytes = 21 * 1024 * 1024;

        private readonly IProfileLogic _profileLogic;

        public ProfileController(IProfileLogic profileLogic)
        {
            _profileLogic = profileLogic;
        }

        /// <summary>Profil des angemeldeten Benutzers.</summary>
        [HttpGet]
        [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> Me(CancellationToken ct)
            => WithUser(async userId => Ok(await _profileLogic.GetProfileAsync(userId, ct)));

        /// <summary>Ersetzt alle Profilfelder.</summary>
        [HttpPut]
        [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> Update(UpdateProfileRequest request, CancellationToken ct)
            => WithUser(async userId => Ok(await _profileLogic.UpdateProfileAsync(userId, request, ct)));

        /// <summary>Lädt ein neues Profilbild hoch (JPEG, PNG oder WebP). Es wird auf 512×512 zugeschnitten und ohne Metadaten gespeichert.</summary>
        [HttpPost]
        [ActionName("Picture")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxUploadRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
        [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
        public Task<IActionResult> UploadPicture(IFormFile file, CancellationToken ct)
            => WithUser(async userId =>
            {
                await using var stream = file.OpenReadStream();
                return Ok(await _profileLogic.UploadProfilePictureAsync(userId, stream, file.Length, ct));
            });

        /// <summary>
        /// Liefert das Profilbild eines Benutzers (nur für angemeldete Benutzer).
        /// Hinweis Frontend: per fetch mit Bearer-Token laden und als Blob-URL anzeigen.
        /// </summary>
        [HttpGet("{userId:long}")]
        [ActionName("Picture")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status304NotModified)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetPicture(long userId, CancellationToken ct)
        {
            var picture = await _profileLogic.GetProfilePictureAsync(userId, ct);
            if (picture == null)
            {
                return NotFound();
            }

            // Bild ändert sich nur über einen neuen Upload (neue URL dank ?v=...), daher langes privates Caching.
            Response.Headers.CacheControl = "private, max-age=86400";
            var etag = new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{userId}-{picture.UpdatedAt.Ticks}\"");
            return File(picture.Content, picture.ContentType, lastModified: new DateTimeOffset(picture.UpdatedAt, TimeSpan.Zero), entityTag: etag);
        }

        /// <summary>Entfernt das Profilbild.</summary>
        [HttpDelete]
        [ActionName("Picture")]
        [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
        public Task<IActionResult> DeletePicture(CancellationToken ct)
            => WithUser(async userId => Ok(await _profileLogic.DeleteProfilePictureAsync(userId, ct)));

        private Task<IActionResult> WithUser(Func<long, Task<IActionResult>> action)
            => Execute(() => CurrentUserId is { } userId
                ? action(userId)
                : Task.FromResult<IActionResult>(Unauthorized()));
    }
}
