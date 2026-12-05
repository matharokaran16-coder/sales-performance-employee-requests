
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SalesPerformanceManagement.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SalesPerformanceManagement.Security
{
    public static class PasswordSessionStamp
    {
        public const string ClaimType = "CapstonePasswordStamp";

        // A fingerprint of the password hash, not the password itself.
        public static string Create(string passwordHash)
        {
            byte[] source = Encoding.UTF8.GetBytes(passwordHash);
            byte[] digest = SHA256.HashData(source);
            return Convert.ToHexString(digest);
        }

        public static bool Matches(string? cookieStamp, string passwordHash)
        {
            if (string.IsNullOrWhiteSpace(cookieStamp))
            {
                return false;
            }

            string currentStamp = Create(passwordHash);

            byte[] supplied = Encoding.ASCII.GetBytes(cookieStamp);
            byte[] expected = Encoding.ASCII.GetBytes(currentStamp);

            return CryptographicOperations.FixedTimeEquals(supplied, expected);
        }
    }

    public static class CookieSessionValidator
    {
        public static async Task ValidateAsync(CookieValidatePrincipalContext context)
        {
            ClaimsPrincipal? principal = context.Principal;

            if (principal?.Identity?.IsAuthenticated != true)
            {
                await RejectSession(context);
                return;
            }

            string? userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            string? cookieRole = principal.FindFirstValue(ClaimTypes.Role);
            string? cookieStamp = principal.FindFirstValue(PasswordSessionStamp.ClaimType);

            if (!int.TryParse(userIdValue, out int userId) ||
                string.IsNullOrWhiteSpace(cookieRole) ||
                string.IsNullOrWhiteSpace(cookieStamp))
            {
                await RejectSession(context);
                return;
            }

            ApplicationDbContext database = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();

            var account = await (from employee in database.Users
                                 join role in database.Roles on employee.RoleId equals role.RoleId
                                 where employee.UserId == userId
                                 select new
                                 {
                                     employee.Name,
                                     employee.IsActive,
                                     employee.PasswordHash,
                                     RoleName = role.RoleName
                                 }).AsNoTracking().FirstOrDefaultAsync();

            if (account == null || !account.IsActive)
            {
                await RejectSession(context);
                return;
            }

            // A role change invalidates permissions stored in the old cookie.
            if (!string.Equals(cookieRole, account.RoleName, StringComparison.Ordinal))
            {
                await RejectSession(context);
                return;
            }

            // A password reset invalidates previously issued cookies.
            if (string.IsNullOrWhiteSpace(account.PasswordHash) ||
                !PasswordSessionStamp.Matches(cookieStamp, account.PasswordHash))
            {
                await RejectSession(context);
                return;
            }

            // Also invalidate an old identity when the account name changes.
            string? cookieName = principal.FindFirstValue(ClaimTypes.Name);

            if (!string.Equals(cookieName, account.Name, StringComparison.Ordinal))
            {
                await RejectSession(context);
            }
        }

        private static async Task RejectSession(CookieValidatePrincipalContext context)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
        }
    }
}
