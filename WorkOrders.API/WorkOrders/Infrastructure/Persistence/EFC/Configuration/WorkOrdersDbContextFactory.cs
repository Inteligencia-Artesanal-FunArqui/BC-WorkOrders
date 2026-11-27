using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>Used only by "dotnet ef" (no DB connection is made to scaffold migrations).</summary>
public class WorkOrdersDbContextFactory : IDesignTimeDbContextFactory<WorkOrdersDbContext>
{
    public WorkOrdersDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DESIGN_TIME_CONNECTION")
                   ?? "Server=localhost;Database=design;User=design;Password=design";
        var b = new DbContextOptionsBuilder<WorkOrdersDbContext>();
        b.UseMySQL(conn);
        return new WorkOrdersDbContext(b.Options);
    }
}
