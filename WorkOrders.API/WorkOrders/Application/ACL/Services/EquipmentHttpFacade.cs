using OsitoPolar.Shared.Caching;
using System.Net.Http.Json;
using OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.WorkOrders.Service.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Equipment Service
/// </summary>
public class EquipmentHttpFacade : IEquipmentContextFacade
{
    private readonly LookupCache? _lookups;
    private readonly HttpClient _httpClient;
    private readonly ILogger<EquipmentHttpFacade> _logger;

    public EquipmentHttpFacade(HttpClient httpClient, ILogger<EquipmentHttpFacade> logger, LookupCache? lookups = null)
    {
        _lookups = lookups;
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<EquipmentDto?> GetEquipmentByIdAsync(int equipmentId)
    {
        try
        {
            _logger.LogInformation("Fetching equipment {EquipmentId} from Equipment Service", equipmentId);

            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Equipment {EquipmentId} not found in Equipment Service", equipmentId);
                return null;
            }

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<EquipmentResponse>();

            if (result == null)
                return null;

            return new EquipmentDto(result.Id, result.Name, result.Type, result.Status, result.OwnerId);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch equipment from Equipment Service");
            return null;
        }
    }

    public Task<bool> EquipmentExistsAsync(int equipmentId) =>
        LookupCache.Cached(_lookups, $"EquipmentHttpFacade:EquipmentExistsAsync:{equipmentId}", () => EquipmentExistsAsyncCore(equipmentId));

    private async Task<bool> EquipmentExistsAsyncCore(int equipmentId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check if equipment exists");
            return false;
        }
    }

    public async Task UpdateEquipmentStatusAsync(int equipmentId, string status)
    {
        try
        {
            _logger.LogInformation("Updating equipment {EquipmentId} status to {Status}", equipmentId, status);

            var request = new UpdateEquipmentStatusRequest(status);
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/equipments/{equipmentId}/status", request);

            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Equipment {EquipmentId} status updated successfully", equipmentId);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to update equipment status");
            throw;
        }
    }
}

/// <summary>
/// Response DTO from Equipment Service
/// </summary>
public record EquipmentResponse(int Id, string Name, string Type, string Status, int OwnerId);

/// <summary>
/// Request DTO for updating equipment status
/// </summary>
public record UpdateEquipmentStatusRequest(string Status);
