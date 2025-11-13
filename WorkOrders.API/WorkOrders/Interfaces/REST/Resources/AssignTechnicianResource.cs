namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

/// <summary>
/// Resource for assigning a technician to a WorkOrder.
/// </summary>
public record AssignTechnicianResource(
    int TechnicianId
);