
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using SalesPerformanceManagement.Services;
using SalesPerformanceManagement.ViewModels;
using System.Security.Claims;

namespace SalesPerformanceManagement.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/requests")]
    public class ApiRequestsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly RequestDecisionProcessor _decisionProcessor;

        public ApiRequestsController(
            ApplicationDbContext context,
            RequestDecisionProcessor decisionProcessor)
        {
            _context = context;
            _decisionProcessor = decisionProcessor;
        }

        // API-3: Submit a new employee request.
        [HttpPost]
        [Authorize(Roles = "Sales Representative")]
        [ValidateAntiForgeryToken]
        public IActionResult Create([FromBody] ApiCreateRequestModel model)
        {
            int? currentUserId = GetCurrentUserId();

            if (currentUserId == null)
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(model.Description))
            {
                return BadRequest(new { message = "A request description is required." });
            }

            RequestType? requestType =
                (from type in _context.RequestTypes
                 where type.RequestTypeId == model.RequestTypeId
                 select type).FirstOrDefault();

            if (requestType == null)
            {
                return BadRequest(new { message = "Invalid request type." });
            }

            RequestStatus? pendingStatus =
                (from status in _context.RequestStatuses
                 where status.StatusName == "Pending"
                 select status).FirstOrDefault();

            if (pendingStatus == null)
            {
                return StatusCode(503, new { message = "Request configuration is unavailable." });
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

            return StatusCode(201, new
            {
                requestId = employeeRequest.RequestId,
                status = "Pending",
                message = "Request submitted successfully."
            });
        }

        // API-4: Approve or reject a Pending request.
        [HttpPost("{id:int}/decision")]
        [Authorize(Roles = "Manager")]
        [ValidateAntiForgeryToken]
        public IActionResult Decide(int id, [FromBody] ApiRequestDecisionModel model)
        {
            int? managerId = GetCurrentUserId();

            if (managerId == null)
            {
                return Forbid();
            }

            if (model == null ||
                (model.Decision != "Approved" && model.Decision != "Rejected"))
            {
                return BadRequest(new
                {
                    message = "Decision must be Approved or Rejected."
                });
            }

            RequestDecisionOutcome outcome =
                _decisionProcessor.Process(id, managerId.Value, model.Decision);

            switch (outcome)
            {
                case RequestDecisionOutcome.Applied:
                    return Ok(new
                    {
                        requestId = id,
                        decision = model.Decision,
                        message = "Request decision saved successfully."
                    });

                case RequestDecisionOutcome.NotFound:
                    return NotFound(new
                    {
                        message = "Request not found."
                    });

                case RequestDecisionOutcome.AlreadyProcessed:
                    return Conflict(new
                    {
                        message = "This request has already been processed."
                    });

                case RequestDecisionOutcome.ConcurrentUpdate:
                    return Conflict(new
                    {
                        message = "Another Manager is processing this request."
                    });

                case RequestDecisionOutcome.MissingStatus:
                    return StatusCode(503, new
                    {
                        message = "Request configuration is unavailable."
                    });

                default:
                    return BadRequest(new
                    {
                        message = "Invalid request decision."
                    });
            }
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
