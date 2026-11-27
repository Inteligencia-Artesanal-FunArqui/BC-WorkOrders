using OsitoPolar.Shared.Caching;
using System.Net.Http.Json;
using OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.WorkOrders.Service.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Profiles Service
/// </summary>
public class ProfilesHttpFacade : IProfilesContextFacade
{
    private readonly LookupCache? _lookups;
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProfilesHttpFacade> _logger;

    public ProfilesHttpFacade(HttpClient httpClient, ILogger<ProfilesHttpFacade> logger, LookupCache? lookups = null)
    {
        _lookups = lookups;
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<TechnicianDto?> GetTechnicianByIdAsync(int technicianId)
    {
        try
        {
            _logger.LogInformation("Fetching technician {TechnicianId} from Profiles Service", technicianId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/technicians/{technicianId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Technician {TechnicianId} not found in Profiles Service", technicianId);
                return null;
            }

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<TechnicianResponse>();

            if (result == null)
                return null;

            return new TechnicianDto(result.Id, result.FullName, result.PhoneNumber, result.IsAvailable);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch technician from Profiles Service");
            return null;
        }
    }

    public async Task<List<TechnicianDto>> GetAvailableTechniciansAsync()
    {
        try
        {
            _logger.LogInformation("Fetching available technicians from Profiles Service");

            var response = await _httpClient.GetAsync("/api/v1/profiles/technicians/available");
            response.EnsureSuccessStatusCode();

            var results = await response.Content.ReadFromJsonAsync<List<TechnicianResponse>>();

            if (results == null)
                return new List<TechnicianDto>();

            return results.Select(r => new TechnicianDto(r.Id, r.FullName, r.PhoneNumber, r.IsAvailable)).ToList();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch available technicians");
            return new List<TechnicianDto>();
        }
    }

    public async Task<bool> TechnicianExistsAsync(int technicianId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/profiles/technicians/{technicianId}");
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check if technician exists");
            return false;
        }
    }
}

/// <summary>
/// Response DTO from Profiles Service for Technician
/// </summary>
public record TechnicianResponse(int Id, string FullName, string PhoneNumber, bool IsAvailable);
