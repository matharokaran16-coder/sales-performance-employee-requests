
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.Services;
using SalesPerformanceManagement.ViewModels;
using System.Security.Claims;

namespace SalesPerformanceManagement.Controllers
{
    [Authorize]
    public class RequestController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly RequestDecisionProcessor _decisionProcessor;

        public RequestController(
            ApplicationDbContext context,
            RequestDecisionProcessor decisionProcessor)
        {
            _context = context;
            _decisionProcessor = decisionProcessor;
        }

        public IActionResult Index()
        {
            if (User.IsInRole("Sales Representative"))
            {
                return RedirectToAction("Mine");
            }

            if (User.IsInRole("Manager"))
            {
                return RedirectToAction("Manage");
            }

            return Forbid();
        }

        [Authorize(Roles = "Sales Representative")]
        [HttpGet]
        public IActionResult Mine()
        {
            int? currentUserId = GetCurrentUserId();

            if (currentUserId == null)
            {
                return Forbid();
            }

            List<RequestListViewModel> requests =
                (from request in _context.Requests
                 join type in _context.RequestTypes on request.RequestTypeId equals type.RequestTypeId
                 join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                 join employee in _context.Users on request.UserId equals employee.UserId
                 where request.UserId == currentUserId.Value
                 orderby request.CreatedDate descending
                 select new RequestListViewModel
                 {
                     RequestId = request.RequestId,
                     UserId = employee.UserId,
                     EmployeeName = employee.Name,
                     RequestTypeName = type.TypeName,
                     StatusName = status.StatusName,
                     CreatedDate = request.CreatedDate,
                     Description = request.Description
                 }).ToList();

            return View(requests);
        }

        [Authorize(Roles = "Sales Representative")]
        [HttpGet]
        public IActionResult Create()
        {
            LoadRequestTypes();
            return View(new CreateRequestViewModel());
        }

        [Authorize(Roles = "Sales Representative")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(CreateRequestViewModel model)
        {
            if (!ModelState.IsValid)
            {
                LoadRequestTypes(model.RequestTypeId);
                return View(model);
            }

            int? currentUserId = GetCurrentUserId();

            if (currentUserId == null)
            {
                return Forbid();
            }

            RequestType? selectedType =
                (from type in _context.RequestTypes
                 where type.RequestTypeId == model.RequestTypeId
                 select type).FirstOrDefault();

            if (selectedType == null)
            {
                ModelState.AddModelError("RequestTypeId", "Please select a valid request type.");
                LoadRequestTypes(model.RequestTypeId);
                return View(model);
            }

            RequestStatus? pendingStatus =
                (from status in _context.RequestStatuses
                 where status.StatusName == "Pending"
                 select status).FirstOrDefault();

            if (pendingStatus == null)
            {
                ModelState.AddModelError(string.Empty, "The request status is not configured correctly.");
                LoadRequestTypes(model.RequestTypeId);
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Description))
            {
                ModelState.AddModelError("Description", "A request description is required.");
                LoadRequestTypes(model.RequestTypeId);
                return View(model);
            }

            Request employeeRequest = new Request
            {
                UserId = currentUserId.Value,
                RequestTypeId = model.RequestTypeId,
                StatusId = pendingStatus.StatusId,
                CreatedDate = DateTime.Now,
                Description = model.Description.Trim()
            };

            _context.Requests.Add(employeeRequest);
            _context.SaveChanges();

            TempData["SuccessMessage"] = "Request submitted successfully and is waiting for Manager approval.";
            return RedirectToAction("Mine");
        }

        [Authorize(Roles = "Manager")]
        [HttpGet]
        public IActionResult Manage()
        {
            List<RequestListViewModel> requests =
                (from request in _context.Requests
                 join type in _context.RequestTypes on request.RequestTypeId equals type.RequestTypeId
                 join status in _context.RequestStatuses on request.StatusId equals status.StatusId
                 join employee in _context.Users on request.UserId equals employee.UserId
                 orderby request.CreatedDate descending
                 select new RequestListViewModel
                 {
                     RequestId = request.RequestId,
                     UserId = employee.UserId,
                     EmployeeName = employee.Name,
                     RequestTypeName = type.TypeName,
                     StatusName = status.StatusName,
                     CreatedDate = request.CreatedDate,
                     Description = request.Description
                 }).ToList();

            return View(requests);
        }

        [Authorize(Roles = "Manager")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Approve(int id)
        {
            return ProcessDecision(id, "Approved");
        }

        [Authorize(Roles = "Manager")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reject(int id)
        {
            return ProcessDecision(id, "Rejected");
        }

        private IActionResult ProcessDecision(int requestId, string decision)
        {
            int? managerId = GetCurrentUserId();

            if (managerId == null)
            {
                return Forbid();
            }

            RequestDecisionOutcome outcome =
                _decisionProcessor.Process(requestId, managerId.Value, decision);

            switch (outcome)
            {
                case RequestDecisionOutcome.Applied:
                    TempData["SuccessMessage"] = "Request " + decision.ToLowerInvariant() + " successfully.";
                    break;

                case RequestDecisionOutcome.NotFound:
                    return NotFound();

                case RequestDecisionOutcome.AlreadyProcessed:
                    TempData["ErrorMessage"] = "This request has already been processed.";
                    break;

                case RequestDecisionOutcome.ConcurrentUpdate:
                    TempData["ErrorMessage"] = "Another Manager updated this request. Refresh the page to see its current status.";
                    break;

                case RequestDecisionOutcome.MissingStatus:
                    TempData["ErrorMessage"] = "Request statuses are not configured correctly.";
                    break;

                default:
                    TempData["ErrorMessage"] = "Invalid request decision.";
                    break;
            }

            return RedirectToAction("Manage");
        }

        private void LoadRequestTypes(int? selectedRequestTypeId = null)
        {
            List<RequestType> requestTypes =
                (from type in _context.RequestTypes
                 orderby type.TypeName
                 select type).ToList();

            ViewBag.RequestTypes = new SelectList(
                requestTypes,
                "RequestTypeId",
                "TypeName",
                selectedRequestTypeId);
        }

        private int? GetCurrentUserId()
        {
            string? userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(userIdValue, out int userId))
            {
                return null;
            }

            return userId;
        }
    }
}
