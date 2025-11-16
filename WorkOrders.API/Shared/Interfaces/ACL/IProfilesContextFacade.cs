namespace OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade interface for communicating with Profiles Service
/// </summary>
public interface IProfilesContextFacade
{
    /// <summary>
    /// Get technician profile by ID from Profiles Service
    /// </summary>
    Task<TechnicianDto?> GetTechnicianByIdAsync(int technicianId);

    /// <summary>
    /// Get all available technicians from Profiles Service
    /// </summary>
    Task<List<TechnicianDto>> GetAvailableTechniciansAsync();

    /// <summary>
    /// Check if a technician exists
    /// </summary>
    Task<bool> TechnicianExistsAsync(int technicianId);
}

/// <summary>
/// DTO for Technician data from Profiles Service
/// </summary>
public record TechnicianDto(
    int Id,
    string FullName,
    string PhoneNumber,
    bool IsAvailable
);
