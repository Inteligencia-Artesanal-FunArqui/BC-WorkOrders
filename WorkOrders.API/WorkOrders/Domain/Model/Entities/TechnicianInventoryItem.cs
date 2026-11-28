namespace OsitoPolar.WorkOrders.Service.Domain.Model.Entities;

/// <summary>Tool or spare part a technician carries (minimal read model for the portal).</summary>
public class TechnicianInventoryItem
{
    public int Id { get; set; }
    public int TechnicianId { get; set; }
    public string Kind { get; set; } = "part";
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal MinQuantity { get; set; }
    public string Unit { get; set; } = "u";

    public TechnicianInventoryItem() { }

    public TechnicianInventoryItem(int technicianId, string kind, string name, string sku, decimal quantity, decimal minQuantity, string unit)
    {
        TechnicianId = technicianId;
        Kind = kind;
        Name = name;
        Sku = sku;
        Quantity = quantity;
        MinQuantity = minQuantity;
        Unit = unit;
    }
}
