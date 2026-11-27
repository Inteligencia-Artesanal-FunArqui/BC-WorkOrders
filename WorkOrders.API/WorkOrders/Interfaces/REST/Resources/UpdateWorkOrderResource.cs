namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

public class UpdateWorkOrderResource
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? IssueDetails { get; set; }
    public DateTimeOffset? ScheduledDate { get; set; }
    public string? TimeSlot { get; set; }
    public string? ServiceAddress { get; set; }
    public string? TechnicianNotes { get; set; }
}
