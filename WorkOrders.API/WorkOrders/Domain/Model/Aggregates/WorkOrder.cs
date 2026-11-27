using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions;

namespace OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;

/// <summary>
/// Represents a work order for refrigeration equipment service,
/// managing its lifecycle from creation to completion and customer feedback.
/// </summary>
public partial class WorkOrder
{
    public int Id { get; private set; }
    public string WorkOrderNumber { get; private set; }
    public int? ServiceRequestId { get; private set; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public string IssueDetails { get; private set; }
    public DateTimeOffset CreationTime { get; private set; }
    public EWorkOrderStatus Status { get; private set; }
    public EPriority Priority { get; private set; }
    public int? AssignedTechnicianId { get; private set; } 
    public DateTimeOffset? ScheduledDate { get; private set; }
    public string TimeSlot { get; private set; }
    public string ServiceAddress { get; private set; }

    public DateTimeOffset? DesiredCompletionDate { get; private set; }
    public DateTimeOffset? ActualCompletionDate { get; private set; }
    public string ResolutionDetails { get; private set; }
    public string TechnicianNotes { get; private set; }
    public decimal? Cost { get; private set; }
    public int? CustomerFeedbackRating { get; private set; } 
    public DateTimeOffset? FeedbackSubmissionDate { get; private set; } 
    public int EquipmentId { get; private set; }
    public EServiceType ServiceType { get; private set; }

    /// <summary>Optimistic concurrency token, bumped on every state change.</summary>
    public int Version { get; private set; }

    /// <summary>True once WorkOrderCompletedEvent was published (exactly-once guard).</summary>
    public bool CompletionEventPublished { get; private set; }

    public bool CompletionEventDue =>
        (Status == EWorkOrderStatus.Resolved || Status == EWorkOrderStatus.Completed) && !CompletionEventPublished;

    public void MarkCompletionEventPublished()
    {
        CompletionEventPublished = true;
        Version++;
    }

    private static readonly IReadOnlyDictionary<EWorkOrderStatus, EWorkOrderStatus[]> Transitions =
        new Dictionary<EWorkOrderStatus, EWorkOrderStatus[]>
        {
            [EWorkOrderStatus.Created] = new[] { EWorkOrderStatus.Assigned, EWorkOrderStatus.Cancelled },
            [EWorkOrderStatus.Assigned] = new[] { EWorkOrderStatus.InProgress, EWorkOrderStatus.OnHold, EWorkOrderStatus.Resolved, EWorkOrderStatus.Cancelled },
            [EWorkOrderStatus.InProgress] = new[] { EWorkOrderStatus.OnHold, EWorkOrderStatus.Resolved, EWorkOrderStatus.Completed, EWorkOrderStatus.Cancelled },
            [EWorkOrderStatus.OnHold] = new[] { EWorkOrderStatus.InProgress, EWorkOrderStatus.Cancelled },
            [EWorkOrderStatus.Resolved] = new[] { EWorkOrderStatus.Completed },
            [EWorkOrderStatus.Completed] = Array.Empty<EWorkOrderStatus>(),
            [EWorkOrderStatus.Cancelled] = Array.Empty<EWorkOrderStatus>(),
        };

    public static bool CanTransition(EWorkOrderStatus from, EWorkOrderStatus to) =>
        from == to || (Transitions.TryGetValue(from, out var next) && next.Contains(to));

    protected WorkOrder()
    {
        WorkOrderNumber = GenerateWorkOrderNumber();
        Title = string.Empty;
        Description = string.Empty;
        IssueDetails = string.Empty;
        CreationTime = DateTimeOffset.UtcNow;
        Status = EWorkOrderStatus.Created;
        Priority = EPriority.Medium;
        TimeSlot = string.Empty;
        ServiceAddress = string.Empty;
        ResolutionDetails = string.Empty;
        TechnicianNotes = string.Empty;
    }

    private string GenerateWorkOrderNumber()
    {
        return $"WO-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper()}";
    }

    public WorkOrder(
        int? serviceRequestId,
        string title,
        string description,
        string issueDetails,
        int equipmentId,
        EServiceType serviceType,
        EPriority initialPriority,
        DateTimeOffset? scheduledDate,
        string timeSlot,
        string serviceAddress) : this()
    {
        ServiceRequestId = serviceRequestId;
        Title = title;
        Description = description;
        IssueDetails = issueDetails;
        EquipmentId = equipmentId;
        ServiceType = serviceType;
        Priority = initialPriority;
        ScheduledDate = scheduledDate;
        TimeSlot = timeSlot;
        ServiceAddress = serviceAddress;
    }
    
    public WorkOrder(
        string title,
        string description,
        string issueDetails,
        int equipmentId,
        EServiceType serviceType,
        string serviceAddress,
        EPriority priority = EPriority.Medium,
        DateTimeOffset? scheduledDate = null,
        string timeSlot = "") : this()
    {
        Title = title;
        Description = description;
        IssueDetails = issueDetails;
        EquipmentId = equipmentId;
        ServiceType = serviceType;
        ServiceAddress = serviceAddress;
        Priority = priority;
        ScheduledDate = scheduledDate;
        TimeSlot = timeSlot;
        ServiceRequestId = null; 
    }

    /// <summary>
    /// Assigns a technician to the Work Order and updates its status.
    /// </summary>
    /// <param name="technicianId">The ID of the technician to assign.</param>
    public void AssignTechnician(int technicianId)
    {
        if (technicianId <= 0)
            throw new ArgumentException("Technician ID must be positive.", nameof(technicianId));
        
        if (AssignedTechnicianId == technicianId && Status != EWorkOrderStatus.Created) return; // idempotent

        AssignedTechnicianId = technicianId;

        if (Status == EWorkOrderStatus.Created)
        {
            Status = EWorkOrderStatus.Assigned;
        }
        Version++;
    }

    public void UpdateStatus(EWorkOrderStatus newStatus)
    {
        if (newStatus == Status) return; // repeating the same status is a no-op
        if (!CanTransition(Status, newStatus))
            throw new InvalidStatusTransitionException("WorkOrder", Status.ToString(), newStatus.ToString());

        Status = newStatus;
        Version++;

        if ((newStatus == EWorkOrderStatus.Completed || newStatus == EWorkOrderStatus.Resolved) && ActualCompletionDate == null)
        {
            ActualCompletionDate = DateTimeOffset.UtcNow;
        }
    }

    public void UpdateSchedule(DateTimeOffset? newScheduledDate, string newTimeSlot)
    {
        ScheduledDate = newScheduledDate;
        TimeSlot = newTimeSlot ?? string.Empty;
    }

    public void AddResolutionDetails(string resolution, string technicianNotes, decimal? cost)
    {
        if (string.IsNullOrWhiteSpace(resolution))
            throw new ArgumentException("Resolution details cannot be empty.", nameof(resolution));

        if (Status != EWorkOrderStatus.Resolved && !CanTransition(Status, EWorkOrderStatus.Resolved))
            throw new InvalidStatusTransitionException("WorkOrder", Status.ToString(), EWorkOrderStatus.Resolved.ToString());

        ResolutionDetails = resolution;
        TechnicianNotes = technicianNotes ?? string.Empty;
        Cost = cost;
        if (Status != EWorkOrderStatus.Resolved) ActualCompletionDate ??= DateTimeOffset.UtcNow;
        Status = EWorkOrderStatus.Resolved;
        Version++;
    }

    public void SetCustomerFeedbackRating(int rating)
    {
        if (rating < 1 || rating > 5)
            throw new ArgumentOutOfRangeException(nameof(rating), "Rating must be between 1 and 5.");
        CustomerFeedbackRating = rating;
        FeedbackSubmissionDate = DateTimeOffset.UtcNow;
    }

    public void UpdatePriority(EPriority newPriority)
    {
        Priority = newPriority;
    }

    /// <summary>Edits descriptive fields; closed orders are read-only.</summary>
    public void UpdateDetails(string? title, string? description, string? issueDetails, DateTimeOffset? scheduledDate,
        string? timeSlot, string? serviceAddress, string? technicianNotes)
    {
        if (Status is EWorkOrderStatus.Completed or EWorkOrderStatus.Resolved or EWorkOrderStatus.Cancelled)
            throw new InvalidOperationException("A closed work order cannot be edited.");
        if (title != null)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));
            Title = title;
        }
        if (description != null) Description = description;
        if (issueDetails != null) IssueDetails = issueDetails;
        if (scheduledDate != null) ScheduledDate = scheduledDate;
        if (timeSlot != null) TimeSlot = timeSlot;
        if (serviceAddress != null) ServiceAddress = serviceAddress;
        if (technicianNotes != null) TechnicianNotes = technicianNotes;
    }

    public void SetTechnicianNotes(string notes) => TechnicianNotes = notes ?? string.Empty;

    public void SetResolutionText(string text) => ResolutionDetails = text ?? string.Empty;

    /// <summary>Only untouched or cancelled orders may be deleted.</summary>
    public bool CanBeRemoved => Status is EWorkOrderStatus.Created or EWorkOrderStatus.Cancelled;
}
