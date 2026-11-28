using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Model.Queries;

namespace OsitoPolar.WorkOrders.Service.Domain.Services;

public interface ITechnicianQueryService
{
    Task<Technician?> Handle(GetTechnicianByIdQuery query);
    Task<Technician?> Handle(GetTechnicianByUserIdQuery query);
    Task<IEnumerable<Technician>> Handle(GetAllTechniciansQuery query);
    Task<double> Handle(GetTechnicianAverageRatingQuery query);
}
