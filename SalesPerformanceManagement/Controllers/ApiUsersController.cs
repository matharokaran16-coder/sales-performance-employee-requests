using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.ViewModels;

namespace SalesPerformanceManagement.Controllers
{
    [ApiController]
    [Route("api/users")]
    [Authorize(Roles = "HR Manager")]
    public class ApiUsersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ApiUsersController(ApplicationDbContext context)
        {
            _context = context;
        }

        // API-1: Create a new employee account.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create([FromBody] ApiCreateUserModel model)
        {
            if (!IsValidPassword(model.Password))
            {
                return BadRequest(new { message = "Password must contain at least 8 characters, including letters and numbers." });
            }

            string name = model.Name.Trim();
            string email = model.Email.Trim();

            // Check that the username and email are not already registered.
            User? duplicateName = (from existingUser in _context.Users where existingUser.Name == name select existingUser).FirstOrDefault();
            User? duplicateEmail = (from existingUser in _context.Users where existingUser.Email == email select existingUser).FirstOrDefault();

            if (duplicateName != null || duplicateEmail != null)
            {
                return Conflict(new { message = "An account with this name or email already exists." });
            }

            // Make sure the selected role and department exist.
            Role? role = (from existingRole in _context.Roles where existingRole.RoleId == model.RoleId select existingRole).FirstOrDefault();
            Department? department = (from existingDepartment in _context.Departments where existingDepartment.DepartmentId == model.DepartmentId select existingDepartment).FirstOrDefault();

            if (role == null || department == null)
            {
                return BadRequest(new { message = "Please provide a valid role and department." });
            }

            // Create the employee account and securely hash the password.
            User user = new User
            {
                Name = name,
                Email = email,
                RoleId = model.RoleId,
                DepartmentId = model.DepartmentId,
                IsActive = true
            };

            PasswordHasher<User> passwordHasher = new PasswordHasher<User>();
            user.PasswordHash = passwordHasher.HashPassword(user, model.Password);

            _context.Users.Add(user);
            _context.SaveChanges();

            return StatusCode(201, new
            {
                message = "User created successfully.",
                userId = user.UserId,
                name = user.Name,
                email = user.Email,
                role = role.RoleName
            });
        }

        // API-2: Update an existing employee account.
        [HttpPut("{id:int}")]
        [ValidateAntiForgeryToken]
        public IActionResult Update(int id, [FromBody] ApiUpdateUserModel model)
        {
            User? user = (from existingUser in _context.Users where existingUser.UserId == id select existingUser).FirstOrDefault();

            if (user == null)
            {
                return NotFound(new { message = "Employee was not found." });
            }

            string name = model.Name.Trim();
            string email = model.Email.Trim();

            // Make sure another employee does not already use this name or email.
            User? duplicateName = (from existingUser in _context.Users where existingUser.Name == name && existingUser.UserId != id select existingUser).FirstOrDefault();
            User? duplicateEmail = (from existingUser in _context.Users where existingUser.Email == email && existingUser.UserId != id select existingUser).FirstOrDefault();

            if (duplicateName != null || duplicateEmail != null)
            {
                return Conflict(new { message = "Another employee already has that name or email." });
            }

            // Validate the selected role and department.
            Role? role = (from existingRole in _context.Roles where existingRole.RoleId == model.RoleId select existingRole).FirstOrDefault();
            Department? department = (from existingDepartment in _context.Departments where existingDepartment.DepartmentId == model.DepartmentId select existingDepartment).FirstOrDefault();

            if (role == null || department == null)
            {
                return BadRequest(new { message = "Please provide a valid role and department." });
            }

            // Only validate and replace the password if a new one was supplied.
            if (!string.IsNullOrWhiteSpace(model.NewPassword) && !IsValidPassword(model.NewPassword))
            {
                return BadRequest(new { message = "New password must contain at least 8 characters, including letters and numbers." });
            }

            user.Name = name;
            user.Email = email;
            user.RoleId = model.RoleId;
            user.DepartmentId = model.DepartmentId;

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                PasswordHasher<User> passwordHasher = new PasswordHasher<User>();
                user.PasswordHash = passwordHasher.HashPassword(user, model.NewPassword);
            }

            _context.SaveChanges();

            return Ok(new
            {
                message = "User updated successfully.",
                userId = user.UserId,
                name = user.Name,
                email = user.Email,
                role = role.RoleName
            });
        }

        // Checks the password requirements from the project proposal.
        private bool IsValidPassword(string? password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            {
                return false;
            }

            bool hasLetter = false;
            bool hasNumber = false;

            foreach (char character in password)
            {
                if (char.IsLetter(character))
                {
                    hasLetter = true;
                }

                if (char.IsDigit(character))
                {
                    hasNumber = true;
                }
            }

            return hasLetter && hasNumber;
        }
    }
}