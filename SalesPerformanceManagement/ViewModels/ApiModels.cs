using System.ComponentModel.DataAnnotations;

namespace SalesPerformanceManagement.ViewModels
{
    // JSON data for creating an employee.
    public class ApiCreateUserModel
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string Password { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int RoleId { get; set; }

        [Range(1, int.MaxValue)]
        public int DepartmentId { get; set; }
    }

    // JSON data for updating an existing employee.
    public class ApiUpdateUserModel
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int RoleId { get; set; }

        [Range(1, int.MaxValue)]
        public int DepartmentId { get; set; }

        public string? NewPassword { get; set; }
    }

    // JSON data submitted by a Sales Representative.
    public class ApiCreateRequestModel
    {
        [Range(1, int.MaxValue)]
        public int RequestTypeId { get; set; }

        [Required]
        [StringLength(1000)]
        public string Description { get; set; } = string.Empty;
    }

    // JSON data for the Manager's decision.
    public class ApiRequestDecisionModel
    {
        [Required]
        [RegularExpression("^(Approved|Rejected)$")]
        public string Decision { get; set; } = string.Empty;
    }

    // Safe employee data returned by the directory API.
    // Password hashes are deliberately excluded.
    public class ApiEmployeeListItem
    {
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string DepartmentName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public decimal TotalSales { get; set; }
        public decimal TargetCompletionPercentage { get; set; }
    }

    // Contains both employee results and pagination details.
    public class ApiEmployeeListResponse
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public List<ApiEmployeeListItem> Employees { get; set; } = new List<ApiEmployeeListItem>();
    }
}