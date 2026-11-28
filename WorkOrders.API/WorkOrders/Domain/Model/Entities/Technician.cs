using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;

namespace OsitoPolar.WorkOrders.Service.Domain.Model.Entities;

public class Technician
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Specialization { get; set; }
    public string Phone { get; set; }
    public string Email { get; set; }
    public decimal Rating { get; set; }
    public string Availability { get; set; }
    public int CompanyId { get; set; }

    /// <summary>IAM user this technician logs in as (null until linked).</summary>
    public int? UserId { get; set; }

    public Technician()
    {
        Name = string.Empty;
        Specialization = string.Empty;
        Phone = string.Empty;
        Email = string.Empty;
        Availability = string.Empty;
        CompanyId = 0;
        Rating = 0.0m;
    }


    public Technician(string name, string specialization, string phone, string email, string availability, int companyId)
    {
        Name = name;
        Specialization = specialization;
        Phone = phone;
        Email = email;
        Availability = availability;
        CompanyId = companyId;
        Rating = 0.0m;
    }

    public Technician(CreateTechnicianCommand command)
        : this(command.Name, command.Specialization, command.Phone, command.Email, command.Availability, command.CompanyId)
    {
    }

    public void Update(string? name, string? specialization, string? phone, string? email, string? availability)
    {
        if (name != null) Name = name;
        if (specialization != null) Specialization = specialization;
        if (phone != null) Phone = phone;
        if (email != null) Email = email;
        if (availability != null) Availability = availability;
    }
}
