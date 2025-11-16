namespace OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade interface for communicating with Notifications Service
/// </summary>
public interface INotificationsContextFacade
{
    /// <summary>
    /// Notify when a work order is created
    /// </summary>
    Task NotifyWorkOrderCreatedAsync(string technicianEmail, int workOrderId, string workOrderTitle);

    /// <summary>
    /// Notify when a work order status changes
    /// </summary>
    Task NotifyWorkOrderStatusChangedAsync(string recipientEmail, int workOrderId, string newStatus);

    /// <summary>
    /// Notify when a technician is assigned
    /// </summary>
    Task NotifyTechnicianAssignedAsync(string technicianEmail, int workOrderId, string workOrderTitle);
}
