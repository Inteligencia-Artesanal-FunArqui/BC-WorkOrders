using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.WorkOrders.Service.Application.Internal.Portal;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Pipeline.Middleware;
using Swashbuckle.AspNetCore.Annotations;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST;

/// <summary>Technician portal: everything is scoped to the technician linked to the authenticated user.</summary>
[ApiController]
[Route("api/v1/technician/me")]
[Produces(MediaTypeNames.Application.Json)]
[RequireRoles("technician")]
[SwaggerTag("Technician Portal Endpoints")]
public class TechnicianPortalController(TechnicianPortalService portal) : ControllerBase
{
    private int UserId => HttpContext.GetCaller()!.Id;

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard() => Ok(await portal.Dashboard(UserId, DateTimeOffset.UtcNow));

    [HttpGet("work-orders")]
    public async Task<IActionResult> WorkOrders([FromQuery] string? status) => Ok(await portal.WorkOrders(UserId, status));

    [HttpPatch("work-orders/{id:int}")]
    public async Task<IActionResult> PatchWorkOrder(int id, [FromBody] PortalPatch patch) => Ok(await portal.Patch(UserId, id, patch));

    [HttpGet("equipment")]
    public async Task<IActionResult> Equipment() => Ok(await portal.Equipment(UserId));

    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory() => Ok(await portal.Inventory(UserId));

    [HttpGet("history")]
    public async Task<IActionResult> History() => Ok(await portal.History(UserId));
}
