using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SalesPerformanceManagement.Controllers
{
    [ApiController]
    [Route("api/security")]
    [Authorize]
    public class ApiSecurityController : ControllerBase
    {
        private readonly IAntiforgery _antiforgery;

        public ApiSecurityController(IAntiforgery antiforgery)
        {
            _antiforgery = antiforgery;
        }

        // Issues a CSRF token for authenticated API requests.
        [HttpGet("csrf")]
        public IActionResult GetCsrfToken()
        {
            AntiforgeryTokenSet tokens = _antiforgery.GetAndStoreTokens(HttpContext);

            Response.Headers.CacheControl = "no-store";

            return Ok(new
            {
                token = tokens.RequestToken,
                headerName = "X-CSRF-TOKEN"
            });
        }
    }
}