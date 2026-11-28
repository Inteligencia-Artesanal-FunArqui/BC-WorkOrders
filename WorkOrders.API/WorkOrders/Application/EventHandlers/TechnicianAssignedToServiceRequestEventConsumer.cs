using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.WorkOrders.Service.Application.EventHandlers;

public class TechnicianAssignedToServiceRequestEventConsumer : IConsumer<TechnicianAssignedToServiceRequestEvent>
{
    private readonly ILogger<TechnicianAssignedToServiceRequestEventConsumer> _logger;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly IInbox _inbox;

    public TechnicianAssignedToServiceRequestEventConsumer(
        ILogger<TechnicianAssignedToServiceRequestEventConsumer> logger,
        IWorkOrderRepository workOrderRepository,
        IInbox inbox)
    {
        _logger = logger;
        _workOrderRepository = workOrderRepository;
        _inbox = inbox;
    }

    public async Task Consume(ConsumeContext<TechnicianAssignedToServiceRequestEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[WorkOrders] Received TechnicianAssignedEvent for ServiceRequestId={ServiceRequestId}, TechnicianId={TechnicianId}",
            eventData.ServiceRequestId, eventData.TechnicianId);

        try
        {
            var processed = await _inbox.RunOnceAsync("TechnicianAssigned",
                $"sr:{eventData.ServiceRequestId}:tech:{eventData.TechnicianId}", async () =>
            {
                var workOrder = await _workOrderRepository.FindByServiceRequestIdAsync(eventData.ServiceRequestId);
                if (workOrder == null)
                {
                    // ServiceRequestAccepted may still be in flight: fail so the bus retries (nothing is recorded).
                    throw new InvalidOperationException(
                        $"WorkOrder for ServiceRequest {eventData.ServiceRequestId} does not exist yet");
                }
                workOrder.AssignTechnician(eventData.TechnicianId);
                _workOrderRepository.Update(workOrder);
            });

            if (!processed)
                _logger.LogInformation("[WorkOrders] Duplicate TechnicianAssigned for SR {ServiceRequestId} ignored", eventData.ServiceRequestId);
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
