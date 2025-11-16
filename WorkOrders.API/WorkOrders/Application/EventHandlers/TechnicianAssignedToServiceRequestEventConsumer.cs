using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;

namespace OsitoPolar.WorkOrders.Service.Application.EventHandlers;

public class TechnicianAssignedToServiceRequestEventConsumer : IConsumer<TechnicianAssignedToServiceRequestEvent>
{
    private readonly ILogger<TechnicianAssignedToServiceRequestEventConsumer> _logger;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly IUnitOfWork _unitOfWork;

    public TechnicianAssignedToServiceRequestEventConsumer(
        ILogger<TechnicianAssignedToServiceRequestEventConsumer> logger,
        IWorkOrderRepository workOrderRepository,
        IUnitOfWork unitOfWork)
    {
        _logger = logger;
        _workOrderRepository = workOrderRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task Consume(ConsumeContext<TechnicianAssignedToServiceRequestEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[WorkOrders] Received TechnicianAssignedEvent for ServiceRequestId={ServiceRequestId}, TechnicianId={TechnicianId}",
            eventData.ServiceRequestId, eventData.TechnicianId);

        try
        {
            // Find work order by service request ID
            var workOrder = await _workOrderRepository.FindByServiceRequestIdAsync(eventData.ServiceRequestId);

            if (workOrder != null)
            {
                // Update technician assignment
                workOrder.AssignTechnician(eventData.TechnicianId);
                _workOrderRepository.Update(workOrder);
                await _unitOfWork.CompleteAsync();

                _logger.LogInformation(
                    "[WorkOrders] Assigned Technician {TechnicianId} to WorkOrder {WorkOrderId}",
                    eventData.TechnicianId, workOrder.Id);
            }
            else
            {
                _logger.LogWarning(
                    "[WorkOrders] WorkOrder not found for ServiceRequestId={ServiceRequestId}",
                    eventData.ServiceRequestId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[WorkOrders] Error processing TechnicianAssignedEvent for ServiceRequestId={ServiceRequestId}",
                eventData.ServiceRequestId);
            throw;
        }
    }
}
