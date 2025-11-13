using System.ComponentModel.DataAnnotations;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

public class UpdateWorkOrderStatusResource
{
    [Required]
    public EWorkOrderStatus NewStatus { get; set; } 
}