using Shared.Interfaces.Data;
using Shared.Models.Internal.Auth;

namespace Web.Api.Auth
{
    public class HttpContextCurrentUserProvider : ICurrentUserProvider
    {
        private const string SystemUser = "system";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public HttpContextCurrentUserProvider(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string CurrentUserName
        {
            get
            {
                var user = _httpContextAccessor.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true)
                {
                    return SystemUser;
                }

                return user.FindFirst(AuthClaimTypes.Name)?.Value ?? SystemUser;
            }
        }
    }
}
