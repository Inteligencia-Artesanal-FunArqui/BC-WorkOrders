using Cortex.Mediator;
using OsitoPolar.WorkOrders.Service.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;

namespace OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;

public class TechnicianCommandService(ITechnicianRepository technicianRepository, IUnitOfWork unitOfWork, IMediator domainEventPublisher,
    IWorkOrderRepository workOrderRepository)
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

    public async Task<Technician?> Handle(UpdateTechnicianCommand command)
    {
        var technician = await technicianRepository.FindByIdAsync(command.TechnicianId);
        if (technician == null) return null;
        if (command.Name != null && string.IsNullOrWhiteSpace(command.Name))
            throw new ArgumentException("Name is required.");
        technician.Update(command.Name?.Trim(), command.Specialization, command.Phone, command.Email, command.Availability);
        technicianRepository.Update(technician);
        await unitOfWork.CompleteAsync();
        return technician;
    }

    public async Task<bool> Handle(DeleteTechnicianCommand command)
    {
        var technician = await technicianRepository.FindByIdAsync(command.TechnicianId);
        if (technician == null) return false;
        var open = (await workOrderRepository.ListAsync()).Any(w => w.AssignedTechnicianId == technician.Id
            && w.Status is Domain.Model.ValueObjects.EWorkOrderStatus.Assigned or Domain.Model.ValueObjects.EWorkOrderStatus.InProgress
                or Domain.Model.ValueObjects.EWorkOrderStatus.OnHold);
        if (open) throw new InvalidOperationException("The technician has active work assigned.");
        technicianRepository.Remove(technician);
        await unitOfWork.CompleteAsync();
        return true;
    }

    public async Task<Technician?> Handle(LinkTechnicianUserCommand command)
    {
        var technician = await technicianRepository.FindByIdAsync(command.TechnicianId);
        if (technician == null) return null;
        if (command.UserId <= 0) throw new ArgumentException("User id must be positive.");
        var taken = (await technicianRepository.ListAsync()).Any(t => t.UserId == command.UserId && t.Id != technician.Id);
        if (taken) throw new InvalidOperationException("That user is already linked to another technician.");
        technician.UserId = command.UserId;
        technicianRepository.Update(technician);
        await unitOfWork.CompleteAsync();
        return technician;
    }
}
