
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Models;
using System.Data;

namespace SalesPerformanceManagement.Services
{
    public enum RequestDecisionOutcome
    {
        Applied,
        NotFound,
        AlreadyProcessed,
        InvalidDecision,
        MissingStatus,
        ConcurrentUpdate
    }

    public class RequestDecisionProcessor
    {
        private readonly ApplicationDbContext _context;

        public RequestDecisionProcessor(ApplicationDbContext context)
        {
            _context = context;
        }

        // Runs the entire decision in one database transaction.
        public RequestDecisionOutcome Process(int requestId, int managerId, string decision)
        {
            if (decision != "Approved" && decision != "Rejected")
            {
                return RequestDecisionOutcome.InvalidDecision;
            }

            try
            {
                using IDbContextTransaction transaction =
                    _context.Database.BeginTransaction(IsolationLevel.Serializable);

                RequestStatus? pendingStatus =
                    (from status in _context.RequestStatuses
                     where status.StatusName == "Pending"
                     select status).FirstOrDefault();

                RequestStatus? targetStatus =
                    (from status in _context.RequestStatuses
                     where status.StatusName == decision
                     select status).FirstOrDefault();

                if (pendingStatus == null || targetStatus == null)
                {
                    return RequestDecisionOutcome.MissingStatus;
                }

                Request? employeeRequest =
                    (from request in _context.Requests
                     where request.RequestId == requestId
                     select request).FirstOrDefault();

                if (employeeRequest == null)
                {
                    return RequestDecisionOutcome.NotFound;
                }

                // Recheck Pending inside the same transaction used for saving.
                if (employeeRequest.StatusId != pendingStatus.StatusId)
                {
                    return RequestDecisionOutcome.AlreadyProcessed;
                }

                bool decisionApplied = RequestDecisionService.ApplyDecision(
                    employeeRequest,
                    decision,
                    decision == "Approved" ? targetStatus.StatusId : pendingStatus.StatusId,
                    decision == "Rejected" ? targetStatus.StatusId : pendingStatus.StatusId);

                if (!decisionApplied)
                {
                    return RequestDecisionOutcome.InvalidDecision;
                }

                Approval approval = new Approval
                {
                    RequestId = requestId,
                    ManagerId = managerId,
                    Decision = decision,
                    DecisionDate = DateTime.Now
                };

                _context.Approvals.Add(approval);

                // Both changes are persisted within this transaction.
                _context.SaveChanges();
                transaction.Commit();

                return RequestDecisionOutcome.Applied;
            }
            catch (DbUpdateException error) when (error.InnerException is SqlException sqlError && sqlError.Number == 1205)
            {
                // SQL Server selected this transaction as a deadlock victim.
                return RequestDecisionOutcome.ConcurrentUpdate;
            }
            catch (SqlException error) when (error.Number == 1205)
            {
                return RequestDecisionOutcome.ConcurrentUpdate;
            }
        }
    }
}

