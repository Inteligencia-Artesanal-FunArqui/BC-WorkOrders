using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;

/// <summary>
/// EF Core implementation of IWorkOrderRepository using BaseRepository.
/// </summary>

public class WorkOrderRepository(WorkOrdersDbContext context) : BaseRepository<WorkOrder>(context), IWorkOrderRepository
{

    public async Task<WorkOrder?> FindByWorkOrderNumberAsync(string workOrderNumber)
    {
        return await Context.Set<WorkOrder>().FirstOrDefaultAsync(wo => wo.WorkOrderNumber == workOrderNumber);
    }

    public async Task<WorkOrder?> FindByServiceRequestIdAsync(int serviceRequestId)
    {
        return await Context.Set<WorkOrder>().FirstOrDefaultAsync(wo => wo.ServiceRequestId == serviceRequestId);
    }
}