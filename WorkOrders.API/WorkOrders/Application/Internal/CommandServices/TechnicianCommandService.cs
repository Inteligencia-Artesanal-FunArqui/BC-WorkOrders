using Cortex.Mediator;
using OsitoPolar.WorkOrders.Service.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;

namespace OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;

public class TechnicianCommandService(ITechnicianRepository technicianRepository, IUnitOfWork unitOfWork, IMediator domainEventPublisher)
    : ITechnicianCommandService
{

    public async Task<Technician?> Handle(CreateTechnicianCommand command)
    {
        var technician = new Technician(command);
        await technicianRepository.AddAsync(technician);
        await unitOfWork.CompleteAsync();

        await domainEventPublisher.PublishAsync(new TechnicianCreatedEvent(technician.Name, technician.Specialization, technician.Phone, technician.Email, technician.Availability, technician.CompanyId));
        return technician;
    }
}
