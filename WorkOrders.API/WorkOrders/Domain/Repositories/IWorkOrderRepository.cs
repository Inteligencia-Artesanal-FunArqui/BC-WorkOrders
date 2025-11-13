using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories; 

namespace OsitoPolar.WorkOrders.Service.Domain.Repositories;

/// <summary>
/// Defines the contract for data access operations for WorkOrder aggregate.
/// </summary>
public interface IWorkOrderRepository : IBaseRepository<WorkOrder> 
{
    Task<WorkOrder?> FindByWorkOrderNumberAsync(string workOrderNumber);
    Task<WorkOrder?> FindByServiceRequestIdAsync(int serviceRequestId);
}