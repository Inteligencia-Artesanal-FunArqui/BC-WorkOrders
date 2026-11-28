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
        builder.Entity<Technician>().HasIndex(t => t.UserId).HasDatabaseName("ix_technicians_user_id");

        // Technician portal read models
        builder.Entity<WorkOrderChecklistItem>().ToTable("work_order_checklist_items");
        builder.Entity<WorkOrderChecklistItem>().HasKey(i => i.Id);
        builder.Entity<WorkOrderChecklistItem>().Property(i => i.Id).ValueGeneratedOnAdd();
        builder.Entity<WorkOrderChecklistItem>().Property(i => i.Label).IsRequired().HasMaxLength(200);
        builder.Entity<WorkOrderChecklistItem>().HasIndex(i => i.WorkOrderId).HasDatabaseName("ix_checklist_work_order");

        builder.Entity<TechnicianInventoryItem>().ToTable("technician_inventory_items");
        builder.Entity<TechnicianInventoryItem>().HasKey(i => i.Id);
        builder.Entity<TechnicianInventoryItem>().Property(i => i.Id).ValueGeneratedOnAdd();
        builder.Entity<TechnicianInventoryItem>().Property(i => i.Name).IsRequired().HasMaxLength(200);
        builder.Entity<TechnicianInventoryItem>().Property(i => i.Quantity).HasPrecision(10, 2);
        builder.Entity<TechnicianInventoryItem>().Property(i => i.MinQuantity).HasPrecision(10, 2);
        builder.Entity<TechnicianInventoryItem>().HasIndex(i => i.TechnicianId).HasDatabaseName("ix_inventory_technician");
    }
}
