using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SalesPerformanceManagement.Controllers
{
    // Handles ending an authenticated employee session.
    [Authorize]
    public class SessionController : Controller
    {
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync("CapstoneCookie");
            return RedirectToAction("Login", "Account");
        }
    }
}