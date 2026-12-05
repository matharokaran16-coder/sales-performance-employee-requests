
using Microsoft.AspNetCore.Http;

namespace SalesPerformanceManagement.Security
{
    // Adds security-related HTTP headers to application responses.
    public class SecurityHeadersMiddleware
    {
        private readonly RequestDelegate _next;

        public SecurityHeadersMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            IHeaderDictionary headers = context.Response.Headers;

            // Prevent browsers from guessing content types.
            headers["X-Content-Type-Options"] = "nosniff";

            // Prevent this application from being embedded in another website's frame.
            headers["X-Frame-Options"] = "DENY";

            // Limit information sent through the Referer header.
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

            // Disable browser capabilities that the project does not require.
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

            // Prevent authenticated pages and API results from being stored in browser caches.
            if (context.User.Identity?.IsAuthenticated == true)
            {
                headers["Cache-Control"] = "no-store, no-cache, max-age=0";
                headers["Pragma"] = "no-cache";
                headers["Expires"] = "0";
            }

            await _next(context);
        }
    }
}
