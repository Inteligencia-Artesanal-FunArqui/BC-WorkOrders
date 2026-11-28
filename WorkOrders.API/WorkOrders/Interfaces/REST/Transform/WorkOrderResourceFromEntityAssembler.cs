using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
using OsitoPolar.WorkOrders.Service.Shared.Contracts;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

/// <summary>
/// Assembles a WorkOrderResource from a WorkOrder entity.
/// </summary>
public static class WorkOrderResourceFromEntityAssembler
{
    public static WorkOrderResource ToResourceFromEntity(WorkOrder entity)
    {
        return new WorkOrderResource(
            entity.Id,
            entity.WorkOrderNumber,
            entity.ServiceRequestId,
            entity.Title,
            entity.Description,
            entity.IssueDetails,
            entity.CreationTime,
            SnakeCase.Of(entity.Status),
            SnakeCase.Of(entity.Priority),
            entity.AssignedTechnicianId,
            entity.ScheduledDate,
            entity.TimeSlot,
            entity.ServiceAddress,
            entity.DesiredCompletionDate,
            entity.ActualCompletionDate,
            entity.ResolutionDetails,
            entity.TechnicianNotes,
            entity.Cost,
            entity.CustomerFeedbackRating,
            entity.FeedbackSubmissionDate,
            entity.EquipmentId, 
            entity.ServiceType.ToString() 
        );
    }
}