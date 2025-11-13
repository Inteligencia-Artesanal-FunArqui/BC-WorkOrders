using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.WorkOrders.Service.Domain.Model.Commands;  

/// <summary>
/// Command to update the status of an existing WorkOrder.
/// </summary>
public record UpdateWorkOrderStatusCommand(
    int WorkOrderId,
    EWorkOrderStatus NewStatus
);