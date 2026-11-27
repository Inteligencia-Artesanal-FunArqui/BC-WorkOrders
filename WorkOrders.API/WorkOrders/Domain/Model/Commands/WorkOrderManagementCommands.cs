namespace OsitoPolar.WorkOrders.Service.Domain.Model.Commands;

public record UpdateWorkOrderDetailsCommand(int WorkOrderId, string? Title, string? Description, string? IssueDetails,
    DateTimeOffset? ScheduledDate, string? TimeSlot, string? ServiceAddress, string? TechnicianNotes);
public record DeleteWorkOrderCommand(int WorkOrderId);
