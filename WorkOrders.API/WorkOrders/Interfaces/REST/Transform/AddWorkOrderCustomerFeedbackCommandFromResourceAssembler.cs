using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

/// <summary>
/// Assembles an AddWorkOrderCustomerFeedbackCommand from an AddCustomerFeedbackResource.
/// </summary>
public static class AddWorkOrderCustomerFeedbackCommandFromResourceAssembler
{
    public static AddWorkOrderCustomerFeedbackCommand ToCommandFromResource(int workOrderId, AddCustomerFeedbackResource resource)
    {
        return new AddWorkOrderCustomerFeedbackCommand(
            workOrderId,
            resource.Rating
            );
    }
}