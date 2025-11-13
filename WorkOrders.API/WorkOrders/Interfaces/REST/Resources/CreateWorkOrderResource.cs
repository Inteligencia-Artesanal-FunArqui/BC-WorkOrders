using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for creating a new WorkOrder.
/// Designed to support both manual and ServiceRequest-driven creation.
/// </summary>
public record CreateWorkOrderResource(
    string Title,
    string Description,
    string IssueDetails,
    int EquipmentId,
    EServiceType ServiceType,
    string ServiceAddress,
    EPriority Priority,
    int? ServiceRequestId = null,
    DateTimeOffset? ScheduledDate = null,
    string? TimeSlot = null
);