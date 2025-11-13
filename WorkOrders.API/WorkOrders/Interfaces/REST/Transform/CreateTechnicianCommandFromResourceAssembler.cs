using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

public static class CreateTechnicianCommandFromResourceAssembler
{
    public static CreateTechnicianCommand ToCommandFromResource(
        CreateTechnicianResource resource)
    {
        return new CreateTechnicianCommand(
            resource.Name,
            resource.Specialization,
            resource.Phone,
            resource.Email,
            resource.Availability,
            resource.CompanyId
        );
    }
}
