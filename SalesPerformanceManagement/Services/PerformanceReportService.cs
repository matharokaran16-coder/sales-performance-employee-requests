using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.ViewModels;

namespace SalesPerformanceManagement.Services
{
    // Builds an employee performance report using the existing calculation rules.
    public class PerformanceReportService
    {
        private readonly ApplicationDbContext _context;

        public PerformanceReportService(ApplicationDbContext context)
        {
            _context = context;
        }

        public EmployeePerformanceViewModel? BuildReport(int userId)
        {
            User? user = (from existingUser in _context.Users where existingUser.UserId == userId select existingUser).FirstOrDefault();

            if (user == null)
            {
                return null;
            }

            List<SalesTarget> assignedTargets = (from assignment in _context.EmployeeTargets
                                                 join target in _context.SalesTargets on assignment.TargetId equals target.TargetId
                                                 where assignment.UserId == userId
                                                 orderby target.StartDate descending
                                                 select target).ToList();

            List<SalesTargetListViewModel> targetModels = new List<SalesTargetListViewModel>();

            decimal totalTarget = 0;
            DateTime today = DateTime.Today;
            DateTime? reportStartDate = null;
            DateTime? reportEndDate = null;

            foreach (SalesTarget target in assignedTargets)
            {
                bool isActive = target.StartDate.Date <= today && target.EndDate.Date >= today;

                SalesTargetListViewModel targetModel = new SalesTargetListViewModel
                {
                    TargetId = target.TargetId,
                    SalesRepresentativeName = user.Name,
                    TargetValue = target.TargetValue,
                    Timeframe = target.Timeframe,
                    StartDate = target.StartDate,
                    EndDate = target.EndDate,
                    IsActive = isActive
                };

                targetModels.Add(targetModel);

                if (isActive)
                {
                    totalTarget += target.TargetValue;

                    if (reportStartDate == null || target.StartDate < reportStartDate.Value)
                    {
                        reportStartDate = target.StartDate;
                    }

                    if (reportEndDate == null || target.EndDate > reportEndDate.Value)
                    {
                        reportEndDate = target.EndDate;
                    }
                }
            }

            List<SalesEntry> salesEntries = (from entry in _context.SalesEntries where entry.UserId == userId select entry).ToList();

            decimal totalSales = 0;

            if (reportStartDate != null && reportEndDate != null)
            {
                totalSales = PerformanceCalculator.CalculateTotalSales(salesEntries, reportStartDate.Value, reportEndDate.Value);
            }

            decimal completion = PerformanceCalculator.CalculateTargetCompletion(totalSales, totalTarget);
            decimal productivity = PerformanceCalculator.CalculateProductivityScore(completion);

            return new EmployeePerformanceViewModel
            {
                UserId = user.UserId,
                EmployeeName = user.Name,
                TotalSales = totalSales,
                TotalTarget = totalTarget,
                TargetCompletionPercentage = completion,
                ProductivityScore = productivity,
                AssignedTargets = targetModels
            };
        }
    }
}