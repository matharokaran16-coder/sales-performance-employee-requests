using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Services;
using SalesPerformanceManagement.ViewModels;
using System.Security.Claims;

namespace SalesPerformanceManagement.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize]
    public class ApiReportsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly PerformanceReportService _performanceService;

        public ApiReportsController(ApplicationDbContext context, PerformanceReportService performanceService)
        {
            _context = context;
            _performanceService = performanceService;
        }

        // API-5: Managers can retrieve reports for any employee.
        // Sales Representatives can retrieve only their own report.
        [HttpGet("performance/{employeeId:int}")]
        [Authorize(Roles = "Manager,Sales Representative")]
        public IActionResult Performance(int employeeId)
        {
            if (User.IsInRole("Sales Representative"))
            {
                string? userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

                if (!int.TryParse(userIdValue, out int currentUserId))
                {
                    return Forbid();
                }

                if (currentUserId != employeeId)
                {
                    return Forbid();
                }
            }

            EmployeePerformanceViewModel? report = _performanceService.BuildReport(employeeId);

            if (report == null)
            {
                return NotFound(new { message = "Employee was not found." });
            }

            return Ok(report);
        }

        // API-6: Retrieve employees with optional searching, filtering and sorting.
        [HttpGet("employees")]
        [Authorize(Roles = "HR Manager,Manager")]
        public IActionResult Employees(string? search, int? roleId, string sortBy = "name", int pageSize = 10)
        {
            return GetEmployeeList(search, roleId, sortBy, 1, pageSize);
        }

        // API-7: Retrieve a specific page of employee results.
        [HttpGet("employees/page/{pageNumber:int}")]
        [Authorize(Roles = "HR Manager,Manager")]
        public IActionResult EmployeesPage(int pageNumber, string? search, int? roleId, string sortBy = "name", int pageSize = 10)
        {
            return GetEmployeeList(search, roleId, sortBy, pageNumber, pageSize);
        }

        // Shared directory logic so API-6 and API-7 use the same rules.
        private IActionResult GetEmployeeList(string? search, int? roleId, string sortBy, int page, int pageSize)
        {
            // Only return fields needed by the directory, never password hashes.
            List<ApiEmployeeListItem> employees = (from user in _context.Users
                                                   join role in _context.Roles on user.RoleId equals role.RoleId
                                                   join department in _context.Departments on user.DepartmentId equals department.DepartmentId
                                                   select new ApiEmployeeListItem
                                                   {
                                                       UserId = user.UserId,
                                                       Name = user.Name,
                                                       Email = user.Email,
                                                       RoleId = user.RoleId,
                                                       RoleName = role.RoleName,
                                                       DepartmentName = department.DepartmentName,
                                                       IsActive = user.IsActive
                                                   }).ToList();

            string searchText = search?.Trim() ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                employees = (from employee in employees
                             where employee.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase)
                             select employee).ToList();
            }

            if (roleId.HasValue && roleId.Value > 0)
            {
                employees = (from employee in employees
                             where employee.RoleId == roleId.Value
                             select employee).ToList();
            }

            // Calculate performance data using the same rules as the dashboard.
            foreach (ApiEmployeeListItem employee in employees)
            {
                if (employee.RoleName == "Sales Representative")
                {
                    EmployeePerformanceViewModel? report = _performanceService.BuildReport(employee.UserId);

                    if (report != null)
                    {
                        employee.TotalSales = report.TotalSales;
                        employee.TargetCompletionPercentage = report.TargetCompletionPercentage;
                    }
                }
            }

            string selectedSort = (sortBy ?? "name").Trim().ToLowerInvariant();

            if (selectedSort == "sales")
            {
                employees = (from employee in employees
                             orderby employee.TotalSales descending, employee.Name
                             select employee).ToList();
            }
            else if (selectedSort == "completion")
            {
                employees = (from employee in employees
                             orderby employee.TargetCompletionPercentage descending, employee.Name
                             select employee).ToList();
            }
            else
            {
                selectedSort = "name";

                employees = (from employee in employees
                             orderby employee.Name
                             select employee).ToList();
            }

            // Limit page sizes to avoid unnecessarily large responses.
            if (pageSize < 1)
            {
                pageSize = 10;
            }

            if (pageSize > 50)
            {
                pageSize = 50;
            }

            int totalCount = employees.Count;
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

            if (page < 1)
            {
                page = 1;
            }

            if (page > totalPages)
            {
                page = totalPages;
            }

            int skip = (page - 1) * pageSize;

            List<ApiEmployeeListItem> pagedEmployees = employees.Skip(skip).Take(pageSize).ToList();

            ApiEmployeeListResponse response = new ApiEmployeeListResponse
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                Employees = pagedEmployees
            };

            return Ok(response);
        }
    }
}