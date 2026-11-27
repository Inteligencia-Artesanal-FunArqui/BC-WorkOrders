using Microsoft.EntityFrameworkCore;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;

namespace OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration.Extensions;

/// <summary>
/// Model builder extensions for WorkOrders bounded context
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>
    /// Apply WorkOrders bounded context configuration
    /// </summary>
    public static void ApplyWorkOrderConfiguration(this ModelBuilder builder)
    {
        // WorkOrder aggregate
        builder.Entity<WorkOrder>().ToTable("work_orders");
        builder.Entity<WorkOrder>().HasKey(wo => wo.Id);
        builder.Entity<WorkOrder>().Property(wo => wo.Id).ValueGeneratedOnAdd();
        builder.Entity<WorkOrder>().Property(wo => wo.WorkOrderNumber).IsRequired().HasMaxLength(50);
        builder.Entity<WorkOrder>().HasIndex(wo => wo.WorkOrderNumber).IsUnique();
        builder.Entity<WorkOrder>().Property(wo => wo.Version).IsConcurrencyToken();
        builder.Entity<WorkOrder>().HasIndex(wo => wo.ServiceRequestId).IsUnique().HasDatabaseName("ux_work_orders_service_request");

        // Technician entity
        builder.Entity<Technician>().ToTable("technicians");
        builder.Entity<Technician>().HasKey(t => t.Id);
        builder.Entity<Technician>().Property(t => t.Id).ValueGeneratedOnAdd();
    }
}
