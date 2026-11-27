using Microsoft.EntityFrameworkCore;
using EntityFrameworkCore.CreatedUpdatedDate.Extensions;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>
/// Work Orders Bounded Context database context
/// </summary>
public class WorkOrdersDbContext(DbContextOptions<WorkOrdersDbContext> options) : DbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        // Add the created and updated interceptor
        builder.AddCreatedUpdatedInterceptor();
        base.OnConfiguring(builder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Apply Work Orders context configuration
        builder.ApplyWorkOrderConfiguration();
        builder.ApplyInboxConfiguration();

        // Apply snake_case naming convention
        builder.UseSnakeCaseNamingConvention();
    }
}
