namespace OsitoPolar.WorkOrders.Service.Domain.Model.Commands;

public record CreateTechnicianCommand(
    string Name,
    string Specialization,
    string Phone,
    string Email,
    string Availability,
    int CompanyId
);
