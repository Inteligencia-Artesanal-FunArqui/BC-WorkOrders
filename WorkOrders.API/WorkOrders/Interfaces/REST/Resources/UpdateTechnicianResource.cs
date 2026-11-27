namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

public class UpdateTechnicianResource
{
    public string? Name { get; set; }
    public string? Specialization { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Availability { get; set; }
}

public class LinkTechnicianUserResource
{
    public int UserId { get; set; }
}
