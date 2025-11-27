namespace OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

/// <summary>
/// Types of services that can be requested
/// Must match ServiceRequests.Service EServiceType enum
/// </summary>
public enum EServiceType
{
    PreventiveMaintenance = 1,
    CorrectiveMaintenance = 2,
    Installation = 3,
    Diagnostic = 4
}
