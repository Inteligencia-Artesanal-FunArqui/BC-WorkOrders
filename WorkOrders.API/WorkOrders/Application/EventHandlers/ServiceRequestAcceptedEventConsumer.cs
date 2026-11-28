using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.WorkOrders.Service.Application.EventHandlers;

public class ServiceRequestAcceptedEventConsumer : IConsumer<ServiceRequestAcceptedEvent>
{
    private readonly ILogger<ServiceRequestAcceptedEventConsumer> _logger;
    private readonly IWorkOrderRepository _workOrderRepository;
    private readonly IInbox _inbox;

    public ServiceRequestAcceptedEventConsumer(
        ILogger<ServiceRequestAcceptedEventConsumer> logger,
        IWorkOrderRepository workOrderRepository,
        IInbox inbox)
    {
        _logger = logger;
        _workOrderRepository = workOrderRepository;
        _inbox = inbox;
    }

    public async Task Consume(ConsumeContext<ServiceRequestAcceptedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[WorkOrders] Received ServiceRequestAcceptedEvent for ServiceRequestId={ServiceRequestId}, ProviderId={ProviderId}",
            eventData.ServiceRequestId, eventData.ProviderId);

        try
        {
            // Parse enums from event data
            var serviceType = Enum.TryParse<EServiceType>(eventData.ServiceType, true, out var parsedServiceType)
                ? parsedServiceType
                : EServiceType.CorrectiveMaintenance; // Default fallback

            var priority = Enum.TryParse<EPriority>(eventData.Priority, true, out var parsedPriority)
                ? parsedPriority
                : EPriority.Medium;

            // Convert DateTime? to DateTimeOffset?
            DateTimeOffset? scheduledDate = eventData.ScheduledDate.HasValue
                ? new DateTimeOffset(eventData.ScheduledDate.Value)
                : null;

            // One work order per service request: redelivery is skipped by the inbox
            // (and by the unique index on service_request_id as a backstop).
            var created = await _inbox.RunOnceAsync("ServiceRequestAccepted", $"sr:{eventData.ServiceRequestId}", async () =>
            {
                var workOrder = new WorkOrder(
                    serviceRequestId: eventData.ServiceRequestId,
                    title: eventData.Title,
                    description: eventData.Description,
                    issueDetails: eventData.IssueDetails,
                    equipmentId: eventData.EquipmentId,
                    serviceType: serviceType,
                    initialPriority: priority,
                    scheduledDate: scheduledDate,
                    timeSlot: eventData.TimeSlot ?? string.Empty,
                    serviceAddress: eventData.ServiceAddress ?? string.Empty
                );
                await _workOrderRepository.AddAsync(workOrder);
            });

            _logger.LogInformation(
                created ? "[WorkOrders] Created WorkOrder for ServiceRequest {ServiceRequestId}"
                        : "[WorkOrders] Duplicate ServiceRequestAccepted for {ServiceRequestId} ignored",
                eventData.ServiceRequestId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[WorkOrders] Error processing ServiceRequestAcceptedEvent for ServiceRequestId={ServiceRequestId}",
                eventData.ServiceRequestId);
            throw;
        }
    }
}
