using Microsoft.AspNetCore.Mvc;

namespace Service.Api
{
    [ApiController]
    [Route("api/[controller]/[action]")]
    public abstract class ApiControllerBase : ControllerBase
    {

    }
}
