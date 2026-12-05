
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.Security;
using SalesPerformanceManagement.ViewModels;
using System.Security.Claims;

namespace SalesPerformanceManagement.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AccountController(ApplicationDbContext context)
        {
            _context = context;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Retrieve the employee and the role required for authorization.
            User? user = (from existingUser in _context.Users
                          join role in _context.Roles on existingUser.RoleId equals role.RoleId
                          where existingUser.Name == model.Username
                          select new User
                          {
                              UserId = existingUser.UserId,
                              Name = existingUser.Name,
                              Email = existingUser.Email,
                              PasswordHash = existingUser.PasswordHash,
                              RoleId = existingUser.RoleId,
                              DepartmentId = existingUser.DepartmentId,
                              IsActive = existingUser.IsActive,
                              Role = role
                          }).FirstOrDefault();

            if (user == null || !user.IsActive || user.Role == null || string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return View(model);
            }

            PasswordHasher<User> passwordHasher = new PasswordHasher<User>();

            PasswordVerificationResult passwordResult =
                passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);

            if (passwordResult == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return View(model);
            }

            // Store the fingerprint used to revoke sessions after password changes.
            string passwordStamp = PasswordSessionStamp.Create(user.PasswordHash);

            List<Claim> claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Role, user.Role.RoleName),
                new Claim(PasswordSessionStamp.ClaimType, passwordStamp)
            };

            ClaimsIdentity identity = new ClaimsIdentity(claims, "CapstoneCookie");
            ClaimsPrincipal principal = new ClaimsPrincipal(identity);

            AuthenticationProperties properties = new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true
            };

            await HttpContext.SignInAsync("CapstoneCookie", principal, properties);

            return RedirectToAction("Index", "Home");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}
