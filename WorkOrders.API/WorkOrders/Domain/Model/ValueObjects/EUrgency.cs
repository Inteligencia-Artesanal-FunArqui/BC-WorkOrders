namespace OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

/// <summary>
/// Urgency levels for service requests
/// CRITICAL: Must match ServiceRequests.EUrgency enum exactly for compatibility
/// </summary>
public enum EUrgency
{
    Normal = 1,
    Urgent = 2,
    Emergency = 3
}
