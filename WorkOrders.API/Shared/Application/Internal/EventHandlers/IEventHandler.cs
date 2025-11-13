using Cortex.Mediator.Notifications;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Model.Events;

namespace OsitoPolar.WorkOrders.Service.Shared.Application.Internal.EventHandlers;

public interface IEventHandler<in TEvent> : INotificationHandler<TEvent> where TEvent : IEvent
{
    
}