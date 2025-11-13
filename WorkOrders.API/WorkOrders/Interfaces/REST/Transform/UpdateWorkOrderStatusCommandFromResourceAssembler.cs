using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

public static class UpdateWorkOrderStatusCommandFromResourceAssembler
{
    public static UpdateWorkOrderStatusCommand ToCommandFromResource(int workOrderId, UpdateWorkOrderStatusResource resource)
    {
        return new UpdateWorkOrderStatusCommand(workOrderId, resource.NewStatus);
    }
}