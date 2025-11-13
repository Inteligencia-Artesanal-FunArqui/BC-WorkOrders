using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;

public class TechnicianRepository(WorkOrdersDbContext context) :
    BaseRepository<Technician>(context),
    ITechnicianRepository;
