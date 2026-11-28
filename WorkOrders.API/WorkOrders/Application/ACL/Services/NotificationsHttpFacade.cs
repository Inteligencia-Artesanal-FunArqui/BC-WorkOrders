using System.Net.Http.Json;
using OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.WorkOrders.Service.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Notifications Service
/// </summary>
public class NotificationsHttpFacade : INotificationsContextFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NotificationsHttpFacade> _logger;

    public NotificationsHttpFacade(HttpClient httpClient, ILogger<NotificationsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task NotifyWorkOrderCreatedAsync(string technicianEmail, int workOrderId, string workOrderTitle)
    {
        try
        {
            _logger.LogInformation("Sending work order creation notification to {Email}", technicianEmail);

            var request = new SendEmailRequest(
                To: technicianEmail,
                Subject: "New Work Order Assigned",
                Body: $"You have been assigned to work order #{workOrderId}: {workOrderTitle}",
                IsHtml: false
            );

            var response = await _httpClient.PostAsJsonAsync("/api/v1/notifications/emails", request);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Work order creation notification sent successfully");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send work order creation notification - continuing anyway");
            // Don't throw - notifications are secondary, shouldn't block the main operation
        }
    }

    public async Task NotifyWorkOrderStatusChangedAsync(string recipientEmail, int workOrderId, string newStatus)
    {
        try
        {
            _logger.LogInformation("Sending work order status change notification to {Email}", recipientEmail);

            var request = new SendEmailRequest(
                To: recipientEmail,
                Subject: $"Work Order #{workOrderId} Status Updated",
                Body: $"Work order #{workOrderId} status has been updated to: {newStatus}",
                IsHtml: false
            );

            var response = await _httpClient.PostAsJsonAsync("/api/v1/notifications/emails", request);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Work order status change notification sent successfully");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send work order status change notification");
        }
    }

    public async Task NotifyTechnicianAssignedAsync(string technicianEmail, int workOrderId, string workOrderTitle)
    {
        try
        {
            _logger.LogInformation("Sending technician assignment notification to {Email}", technicianEmail);

            var request = new SendEmailRequest(
                To: technicianEmail,
                Subject: "You've Been Assigned to a Work Order",
                Body: $"Hello! You have been assigned to work order #{workOrderId}: {workOrderTitle}. Please check your dashboard for details.",
                IsHtml: false
            );

            var response = await _httpClient.PostAsJsonAsync("/api/v1/notifications/emails", request);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("Technician assignment notification sent successfully");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send technician assignment notification");
        }
    }
}

/// <summary>
/// Request DTO for sending email via Notifications Service
/// </summary>
public record SendEmailRequest(string To, string Subject, string Body, bool IsHtml);
