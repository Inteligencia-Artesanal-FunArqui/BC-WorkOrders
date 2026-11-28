using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Model.Queries;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Interfaces.ACL;

namespace OsitoPolar.WorkOrders.Service.Application.Internal.QueryServices;

/// <summary>
/// Concrete implementation of ITechnicianQueryService that handles queries related to technicians,
/// including retrieval by ID, listing all technicians, and calculating average ratings based on customer feedback.
/// </summary>
public class TechnicianQueryService(
    ITechnicianRepository technicianRepository,
    IWorkOrderContextFacade workOrderFacade) : ITechnicianQueryService
{
    public async Task<Technician?> Handle(GetTechnicianByIdQuery query)
    {
        return await technicianRepository.FindByIdAsync(query.TechnicianId);
    }

    public async Task<Technician?> Handle(GetTechnicianByUserIdQuery query)
    {
        return (await technicianRepository.ListAsync()).FirstOrDefault(t => t.UserId == query.UserId);
    }

    public async Task<IEnumerable<Technician>> Handle(GetAllTechniciansQuery query)
    {
        return await technicianRepository.ListAsync();
    }

    public async Task<double> Handle(GetTechnicianAverageRatingQuery query)
    {
        var technician = await technicianRepository.FindByIdAsync(query.TechnicianId);
        if (technician == null) return 0.0;

        return await workOrderFacade.GetTechnicianAverageRating(query.TechnicianId);
    }
}
