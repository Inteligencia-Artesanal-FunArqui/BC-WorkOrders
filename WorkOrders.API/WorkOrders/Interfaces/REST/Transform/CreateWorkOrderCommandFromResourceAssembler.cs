using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

/// <summary>
/// Assembles a CreateWorkOrderCommand from a CreateWorkOrderResource.
/// </summary>
public static class CreateWorkOrderCommandFromResourceAssembler
{
    public static CreateWorkOrderCommand ToCommandFromResource(CreateWorkOrderResource resource)
    {
        return new CreateWorkOrderCommand(
            resource.Title,
            resource.Description,
            resource.IssueDetails,
            resource.EquipmentId,
            resource.ServiceType,
            resource.ServiceAddress,
            resource.Priority,
            resource.ServiceRequestId
            //ReportedByUserId: null, 
            //Urgency: null, 
            //resource.ScheduledDate,
            //resource.TimeSlot ?? string.Empty
        );
    }
}