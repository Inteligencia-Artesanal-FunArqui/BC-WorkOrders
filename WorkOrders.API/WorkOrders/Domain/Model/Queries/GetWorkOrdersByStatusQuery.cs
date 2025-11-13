using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.WorkOrders.Service.Domain.Model.Queries;

/// <summary>
/// Represents a query to retrieve Work Orders by their status.
/// </summary>
public record GetWorkOrdersByStatusQuery(EWorkOrderStatus Status);