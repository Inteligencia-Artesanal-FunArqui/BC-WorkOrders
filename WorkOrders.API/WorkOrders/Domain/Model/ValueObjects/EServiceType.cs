namespace OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

/// <summary>
/// Types of services that can be requested
/// </summary>
public enum EServiceType
{
    Maintenance = 1,
    Repair = 2,
    Installation = 3,
    Inspection = 4,
    Emergency = 5
}
