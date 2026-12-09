using Shared.Enums;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Administration;

namespace Logic.Administration
{
    public class ProfileAccessChecker : IProfileAccessChecker
    {
        private readonly IUnitOfWork _unitOfWork;

        public ProfileAccessChecker(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<bool> CanSeeFieldAsync(long targetUserId, long? viewerUserId, ProfileFieldEnum field, CancellationToken ct = default)
        {
            if (targetUserId == viewerUserId)
            {
                return true;
            }

            var profile = await _unitOfWork.Profiles.GetByUserIdAsync(targetUserId, ct);
            return profile != null && ProfileVisibilityRules.CanSeeField(profile, viewerUserId, field);
        }
    }
}
