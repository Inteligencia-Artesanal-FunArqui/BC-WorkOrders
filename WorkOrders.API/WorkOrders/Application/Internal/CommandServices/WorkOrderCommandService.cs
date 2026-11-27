using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Services;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using MassTransit;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;

/// <summary>
/// Concrete implementation of IWorkOrderCommandService. Handles all command operations for Work Orders.
/// </summary>
public class WorkOrderCommandService(
    IWorkOrderRepository workOrderRepository,
    IUnitOfWork unitOfWork,
    IEventBus eventBus,
    IPublishEndpoint publishEndpoint) : IWorkOrderCommandService
{
    public async Task<WorkOrder?> Handle(CreateWorkOrderCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Title))
            throw new ArgumentException("Title is required.");
        if (string.IsNullOrWhiteSpace(command.Description))
            throw new ArgumentException("Description is required.");
        if (string.IsNullOrWhiteSpace(command.IssueDetails))
            throw new ArgumentException("Issue Details are required.");
        if (command.EquipmentId <= 0)
            throw new ArgumentException("Equipment ID must be a positive integer.");
        if (command.ServiceType == default)
            throw new ArgumentException("Service Type is required.");
        if (string.IsNullOrWhiteSpace(command.ServiceAddress))
            throw new ArgumentException("Service Address is required.");
        if (command.Priority == default)
            throw new ArgumentException("Priority is required.");

        WorkOrder workOrder;

        if (command.ServiceRequestId.HasValue)
        {
            // Check if WorkOrder already exists for this ServiceRequest
            var existingWorkOrder = await workOrderRepository.FindByServiceRequestIdAsync(command.ServiceRequestId.Value);
            if (existingWorkOrder != null)
            {
                throw new InvalidOperationException($"A WorkOrder already exists for ServiceRequest ID {command.ServiceRequestId.Value}.");
            }

            workOrder = new WorkOrder(
                command.ServiceRequestId.Value,
                command.Title,
                command.Description,
                command.IssueDetails,
                command.EquipmentId,
                command.ServiceType,
                command.Priority,
                command.ScheduledDate,
                command.TimeSlot,
                command.ServiceAddress
            );
        }
        else
        {
            workOrder = new WorkOrder(
                command.Title,
                command.Description,
                command.IssueDetails,
                command.EquipmentId,
                command.ServiceType,
                command.ServiceAddress,
                command.Priority,
                command.ScheduledDate,
                command.TimeSlot
            );
        }

        await workOrderRepository.AddAsync(workOrder);
        await unitOfWork.CompleteAsync();

        return workOrder;
    }

    public async Task<WorkOrder?> Handle(UpdateWorkOrderStatusCommand command)
    {
        var workOrder = await workOrderRepository.FindByIdAsync(command.WorkOrderId);
        if (workOrder == null) return null;

        var before = workOrder.Status;
        workOrder.UpdateStatus(command.NewStatus); // throws InvalidStatusTransitionException when illegal
        if (before != workOrder.Status)
        {
            workOrderRepository.Update(workOrder);
            await unitOfWork.CompleteAsync(); // DbUpdateConcurrencyException surfaces as 409

            // in-process notification only for real changes (same-status repeats are no-ops)
            if (workOrder.ServiceRequestId.HasValue)
            {
                await eventBus.PublishAsync(new WorkOrderStatusChangedEvent(
                    workOrder.Id, workOrder.ServiceRequestId.Value, workOrder.Status.ToString(), null));
            }
        }

        await PublishCompletionIfDueAsync(workOrder);
        return workOrder;
    }

    /// <summary>
    /// WorkOrderCompletedEvent goes out once, on the first entry into Resolved/Completed.
    /// The flag is saved only after a successful publish, so a failed publish is retried by the next call.
    /// </summary>
    private async Task PublishCompletionIfDueAsync(WorkOrder workOrder)
    {
        if (!workOrder.CompletionEventDue) return;
        if (!workOrder.ServiceRequestId.HasValue) return;

        try
        {
            await publishEndpoint.Publish(new WorkOrderCompletedEvent
            {
                WorkOrderId = workOrder.Id,
                ServiceRequestId = workOrder.ServiceRequestId.Value,
                TechnicianId = workOrder.AssignedTechnicianId ?? 0,
                EquipmentId = workOrder.EquipmentId,
                FinalStatus = workOrder.Status.ToString(),
                CompletionNotes = string.IsNullOrWhiteSpace(workOrder.ResolutionDetails) ? null : workOrder.ResolutionDetails,
                CompletedAt = DateTime.UtcNow
            });
            workOrder.MarkCompletionEventPublished();
            workOrderRepository.Update(workOrder);
            await unitOfWork.CompleteAsync();
        }
        catch (Exception ex) when (ex is not Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            Console.WriteLine($"[WorkOrders] WARNING: Failed to publish WorkOrderCompletedEvent: {ex.Message}");
        }
    }

    public async Task<WorkOrder?> Handle(AssignTechnicianToWorkOrderCommand command)
    {
        var workOrder = await workOrderRepository.FindByIdAsync(command.WorkOrderId);
        if (workOrder == null) return null;

        workOrder.AssignTechnician(command.TechnicianId);
        workOrderRepository.Update(workOrder); 
        await unitOfWork.CompleteAsync();
        return workOrder;
    }

    public async Task<WorkOrder?> Handle(AddWorkOrderResolutionDetailsCommand command)
    {
        var workOrder = await workOrderRepository.FindByIdAsync(command.WorkOrderId);
        if (workOrder == null) return null;

        workOrder.AddResolutionDetails(command.ResolutionDetails, command.TechnicianNotes, command.Cost);
        workOrderRepository.Update(workOrder);
        await unitOfWork.CompleteAsync();

        if (workOrder.ServiceRequestId.HasValue && workOrder.Status == EWorkOrderStatus.Resolved)
        {
            await eventBus.PublishAsync(new WorkOrderStatusChangedEvent(
                workOrder.Id, workOrder.ServiceRequestId.Value, "Resolved", command.ResolutionDetails));
        }

        await PublishCompletionIfDueAsync(workOrder);
        return workOrder;
    }

    public async Task<WorkOrder?> Handle(UpdateWorkOrderDetailsCommand command)
    {
        var workOrder = await workOrderRepository.FindByIdAsync(command.WorkOrderId);
        if (workOrder == null) return null;
        workOrder.UpdateDetails(command.Title, command.Description, command.IssueDetails, command.ScheduledDate,
            command.TimeSlot, command.ServiceAddress, command.TechnicianNotes);
        workOrderRepository.Update(workOrder);
        await unitOfWork.CompleteAsync();
        return workOrder;
    }

    public async Task<bool> Handle(DeleteWorkOrderCommand command)
    {
        var workOrder = await workOrderRepository.FindByIdAsync(command.WorkOrderId);
        if (workOrder == null) return false;
        if (!workOrder.CanBeRemoved)
            throw new InvalidOperationException("Only created or cancelled work orders can be deleted.");
        workOrderRepository.Remove(workOrder);
        await unitOfWork.CompleteAsync();
        return true;
    }
}
