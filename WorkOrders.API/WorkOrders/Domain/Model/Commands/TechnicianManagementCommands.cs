namespace OsitoPolar.WorkOrders.Service.Domain.Model.Commands;

public record UpdateTechnicianCommand(int TechnicianId, string? Name, string? Specialization, string? Phone, string? Email, string? Availability);
public record DeleteTechnicianCommand(int TechnicianId);
public record LinkTechnicianUserCommand(int TechnicianId, int UserId);
