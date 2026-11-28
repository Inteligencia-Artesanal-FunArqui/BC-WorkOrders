namespace OsitoPolar.WorkOrders.Service.Domain.Model.Entities;

/// <summary>One step of the technician's checklist on a work order.</summary>
public class WorkOrderChecklistItem
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool Done { get; set; }
    public int SortOrder { get; set; }

    public WorkOrderChecklistItem() { }

    public WorkOrderChecklistItem(int workOrderId, string label, int sortOrder)
    {
        WorkOrderId = workOrderId;
        Label = label;
        SortOrder = sortOrder;
    }
}
