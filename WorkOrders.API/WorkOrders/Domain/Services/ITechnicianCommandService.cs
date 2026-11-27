using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;

namespace OsitoPolar.WorkOrders.Service.Domain.Services;

public interface ITechnicianCommandService
{
    Task<Technician?> Handle(CreateTechnicianCommand command);
    Task<Technician?> Handle(UpdateTechnicianCommand command);
    Task<bool> Handle(DeleteTechnicianCommand command);
    Task<Technician?> Handle(LinkTechnicianUserCommand command);
}
