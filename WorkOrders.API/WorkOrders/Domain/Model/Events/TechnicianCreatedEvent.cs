using OsitoPolar.WorkOrders.Service.Shared.Domain.Model.Events;

namespace OsitoPolar.WorkOrders.Service.Domain.Model.Events;

public class TechnicianCreatedEvent(string name, string specialization, string phone, string email, string availability, int companyId)
    : IEvent
{
    public string Name { get; } = name;
    public string Specialization { get; } = specialization;
    public string Phone { get; } = phone;
    public string Email { get; } = email;
    public string Availability { get; } = availability;
    public int CompanyId { get; } = companyId;
}
