using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SalesPerformanceManagement.Models;

namespace SalesPerformanceManagement.Data
{
    public class DbInitializer
    {
        public static void Initialize(ApplicationDbContext context)
        {
            // Create or update the tables before reading them.
            context.Database.Migrate();

            EnsureRole(context, "Sales Representative");
            EnsureRole(context, "Manager");
            Role hrRole = EnsureRole(context, "HR Manager");

            Department salesDepartment = EnsureSalesDepartment(context);

            // Only create the first HR account on an empty database.
            // Starting the app again will not reset anyone's password.
            if (context.Users.Any())
            {
                return;
            }

            string? initialPassword = Environment.GetEnvironmentVariable("SPM_BOOTSTRAP_HR_PASSWORD");

            if (string.IsNullOrWhiteSpace(initialPassword))
            {
                throw new InvalidOperationException("Set SPM_BOOTSTRAP_HR_PASSWORD before starting with an empty database.");
            }

            User hrUser = new User
            {
                Name = "HR Manager",
                Email = "hrmanager@company.com",
                RoleId = hrRole.RoleId,
                DepartmentId = salesDepartment.DepartmentId,
                IsActive = true
            };

            PasswordHasher<User> passwordHasher = new PasswordHasher<User>();
            hrUser.PasswordHash = passwordHasher.HashPassword(hrUser, initialPassword);

            context.Users.Add(hrUser);
            context.SaveChanges();
        }

        private static Role EnsureRole(ApplicationDbContext context, string roleName)
        {
            Role? existingRole = (from role in context.Roles
                                  where role.RoleName == roleName
                                  select role).FirstOrDefault();

            if (existingRole != null)
            {
                return existingRole;
            }

            Role newRole = new Role { RoleName = roleName };
            context.Roles.Add(newRole);
            context.SaveChanges();

            return newRole;
        }

        private static Department EnsureSalesDepartment(ApplicationDbContext context)
        {
            Department? existingDepartment = (from department in context.Departments
                                              where department.DepartmentName == "Sales"
                                              select department).FirstOrDefault();

            if (existingDepartment != null)
            {
                return existingDepartment;
            }

            Department newDepartment = new Department { DepartmentName = "Sales" };
            context.Departments.Add(newDepartment);
            context.SaveChanges();

            return newDepartment;
        }
    }
}