using Microsoft.AspNetCore.Mvc;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.Services;
using SalesPerformanceManagement.ViewModels;
using System.Security.Claims;

namespace SalesPerformanceManagement.ViewComponents
{
    // Loads the dashboard data for whichever role is currently logged in.
    public class DashboardOverviewViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _context;
        private readonly PerformanceReportService _performanceService;

        public DashboardOverviewViewComponent(ApplicationDbContext context, PerformanceReportService performanceService)
        {
            _context = context;
            _performanceService = performanceService;
        }

        public IViewComponentResult Invoke()
        {
            DashboardOverviewViewModel model = new DashboardOverviewViewModel
            {
                IsAuthenticated = UserClaimsPrincipal.Identity?.IsAuthenticated == true,
                DisplayName = UserClaimsPrincipal.Identity?.Name ?? "Employee",
                IsHrManager = UserClaimsPrincipal.IsInRole("HR Manager"),
                IsManager = UserClaimsPrincipal.IsInRole("Manager"),
                IsSalesRep = UserClaimsPrincipal.IsInRole("Sales Representative")
            };

            if (!model.IsAuthenticated)
            {
                return View(model);
            }

            if (model.IsHrManager)
            {
                LoadHrDashboard(model);
            }
            else if (model.IsManager)
            {
                LoadManagerDashboard(model);
            }
            else if (model.IsSalesRep)
            {
                LoadSalesDashboard(model);
            }

            return View(model);
        }

        // HR Managers see real account counts and an employee directory preview.
        private void LoadHrDashboard(DashboardOverviewViewModel model)
        {
            List<User> users = (from user in _context.Users select user).ToList();

            model.TotalEmployees = users.Count;
            model.ActiveEmployees = (from user in users where user.IsActive select user).Count();
            model.InactiveEmployees = (from user in users where !user.IsActive select user).Count();
            model.TotalDepartments = (from department in _context.Departments select department).Count();

            model.Employees = (from user in _context.Users
                               join role in _context.Roles on user.RoleId equals role.RoleId
                               join department in _context.Departments on user.DepartmentId equals department.DepartmentId
                               orderby user.Name
                               select new DashboardEmployeePreview
                               {
                                   Name = user.Name,
                                   Email = user.Email,
                                   RoleName = role.RoleName,
                                   DepartmentName = department.DepartmentName,
                                   IsActive = user.IsActive
                               }).Take(6).ToList();
        }

        // Managers see team performance and requests waiting for a decision.
        private void LoadManagerDashboard(DashboardOverviewViewModel model)
        {
            List<User> representatives = (from user in _context.Users
                                          join role in _context.Roles on user.RoleId equals role.RoleId
                                          where role.RoleName == "Sales Representative" && user.IsActive
                                          orderby user.Name
                                          select user).ToList();

            model.ActiveEmployees = representatives.Count;

            List<EmployeePerformanceViewModel> reports = new List<EmployeePerformanceViewModel>();

            foreach (User representative in representatives)
            {
                EmployeePerformanceViewModel? report = _performanceService.BuildReport(representative.UserId);

                if (report != null)
                {
                    reports.Add(report);
                    model.TotalSales += report.TotalSales;
                    model.TotalTarget += report.TotalTarget;
                    model.TotalProductivity += report.ProductivityScore;
                }
            }

            model.CompletionPercentage = PerformanceCalculator.CalculateTargetCompletion(model.TotalSales, model.TotalTarget);
            model.AverageProductivity = reports.Count > 0 ? Math.Round(model.TotalProductivity / reports.Count, 2) : 0;

            model.TeamReports = (from report in reports
                                 orderby report.TargetCompletionPercentage descending, report.EmployeeName
                                 select report).Take(5).ToList();

            model.PendingRequestCount = (from request in _context.Requests
                                         join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                                         where status.StatusName == "Pending"
                                         select request).Count();

            model.Requests = (from request in _context.Requests
                              join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                              join type in _context.RequestTypes on request.RequestTypeId equals type.RequestTypeId
                              join user in _context.Users on request.UserId equals user.UserId
                              where status.StatusName == "Pending"
                              orderby request.CreatedDate descending
                              select new DashboardRequestPreview
                              {
                                  EmployeeName = user.Name,
                                  RequestType = type.TypeName,
                                  Status = status.StatusName,
                                  CreatedDate = request.CreatedDate
                              }).Take(5).ToList();
        }

        // Sales Representatives see only their own sales, targets and requests.
        private void LoadSalesDashboard(DashboardOverviewViewModel model)
        {
            string? userIdValue = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
            {
                return;
            }

            EmployeePerformanceViewModel? report = _performanceService.BuildReport(userId);

            if (report != null)
            {
                model.TotalSales = report.TotalSales;
                model.TotalTarget = report.TotalTarget;
                model.CompletionPercentage = report.TargetCompletionPercentage;
                model.ProductivityScore = report.ProductivityScore;
                model.ActiveTargetCount = (from target in report.AssignedTargets where target.IsActive select target).Count();
            }

            model.SalesEntries = (from entry in _context.SalesEntries
                                  where entry.UserId == userId
                                  orderby entry.SaleDate descending, entry.SalesEntryId descending
                                  select new DashboardSalesPreview
                                  {
                                      ProductType = entry.ProductType,
                                      Quantity = entry.Quantity,
                                      SaleDate = entry.SaleDate
                                  }).Take(5).ToList();

            model.PendingRequestCount = (from request in _context.Requests
                                         join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                                         where request.UserId == userId && status.StatusName == "Pending"
                                         select request).Count();

            model.Requests = (from request in _context.Requests
                              join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                              join type in _context.RequestTypes on request.RequestTypeId equals type.RequestTypeId
                              where request.UserId == userId
                              orderby request.CreatedDate descending
                              select new DashboardRequestPreview
                              {
                                  RequestType = type.TypeName,
                                  Status = status.StatusName,
                                  CreatedDate = request.CreatedDate
                              }).Take(5).ToList();
        }
    }

    // Contains all the data needed to render the role-specific homepage.
    public class DashboardOverviewViewModel
    {
        public bool IsAuthenticated { get; set; }
        public bool IsHrManager { get; set; }
        public bool IsManager { get; set; }
        public bool IsSalesRep { get; set; }
        public string DisplayName { get; set; } = string.Empty;

        public int TotalEmployees { get; set; }
        public int ActiveEmployees { get; set; }
        public int InactiveEmployees { get; set; }
        public int TotalDepartments { get; set; }
        public int ActiveTargetCount { get; set; }
        public int PendingRequestCount { get; set; }

        public decimal TotalSales { get; set; }
        public decimal TotalTarget { get; set; }
        public decimal CompletionPercentage { get; set; }
        public decimal ProductivityScore { get; set; }
        public decimal TotalProductivity { get; set; }
        public decimal AverageProductivity { get; set; }

        public List<DashboardEmployeePreview> Employees { get; set; } = new List<DashboardEmployeePreview>();
        public List<DashboardRequestPreview> Requests { get; set; } = new List<DashboardRequestPreview>();
        public List<DashboardSalesPreview> SalesEntries { get; set; } = new List<DashboardSalesPreview>();
        public List<EmployeePerformanceViewModel> TeamReports { get; set; } = new List<EmployeePerformanceViewModel>();
    }

    public class DashboardEmployeePreview
    {
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class DashboardRequestPreview
    {
        public string EmployeeName { get; set; } = string.Empty;
        public string RequestType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
    }

    public class DashboardSalesPreview
    {
        public string ProductType { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public DateTime SaleDate { get; set; }

    }
}
  