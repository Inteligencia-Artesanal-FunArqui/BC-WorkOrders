using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;

public static class TechnicianResourceFromEntityAssembler
{
    public static TechnicianResource ToResourceFromEntity(Technician entity, decimal averageRating = 0.0m)
    {
        return new TechnicianResource
        (
            entity.Id,
            entity.Name,
            entity.Specialization,
            entity.Phone,
            entity.Email,
            averageRating,
            entity.Availability,
            entity.CompanyId,
            entity.UserId
        );
    }
}
