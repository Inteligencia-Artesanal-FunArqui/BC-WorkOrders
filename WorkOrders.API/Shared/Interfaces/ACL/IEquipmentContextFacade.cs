namespace OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade interface for communicating with Equipment Service
/// </summary>
public interface IEquipmentContextFacade
{
    /// <summary>
    /// Get equipment by ID from Equipment Service
    /// </summary>
    Task<EquipmentDto?> GetEquipmentByIdAsync(int equipmentId);

    /// <summary>
    /// Check if equipment exists
    /// </summary>
    Task<bool> EquipmentExistsAsync(int equipmentId);

    /// <summary>
    /// Update equipment status
    /// </summary>
    Task UpdateEquipmentStatusAsync(int equipmentId, string status);
}

/// <summary>
/// DTO for Equipment data from Equipment Service
/// </summary>
public record EquipmentDto(
    int Id,
    string Name,
    string Type,
    string Status,
    int OwnerId
);
