using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.WorkOrders.Service.Domain.Model.Queries;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;
using OsitoPolar.WorkOrders.Service.Shared.Contracts;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Pipeline.Middleware;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST;

[ApiController]
[Route("api/v1/[controller]")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Available Technician Endpoints")]
public class TechniciansController(ITechnicianCommandService techniciansService,
    ITechnicianQueryService technicianQueryService) : ControllerBase
{
    [HttpPost]
    [SwaggerOperation(
        Summary = "Create Technician",
        Description = "Creates a new technician in the system. Rating is calculated automatically.",
        OperationId = "CreateTechnician")]
    [SwaggerResponse(StatusCodes.Status201Created, "Technician created", typeof(TechnicianResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "The technician could not be created")]
    public async Task<IActionResult> CreateTechnician([FromBody] CreateTechnicianResource resource)
    {
        var createTechnicianCommand = CreateTechnicianCommandFromResourceAssembler
            .ToCommandFromResource(resource);
        var technician = await techniciansService.Handle(createTechnicianCommand);
        if (technician is null)
        {
            return BadRequest("The technician could not be created");
        }
        var createdResource = TechnicianResourceFromEntityAssembler.ToResourceFromEntity(technician, 0.0m);
        return CreatedAtAction(nameof(GetTechnicianById), new { TechnicianId = createdResource.Id }, createdResource);
    }

    [HttpGet]
    [SwaggerOperation(
        Summary = "Get All Technicians",
        Description = "Returns a list of all technicians in the system. Note: AverageRating is 0.0 by default in resource, use GET /{id}/average-rating for actual average.",
        OperationId = "GetAllTechnicians")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of technicians", typeof(IEnumerable<TechnicianResource>))]
    public async Task<IActionResult> GetAllTechnicians([FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var getAllTechniciansQuery = new GetAllTechniciansQuery();
        var technicians = await technicianQueryService.Handle(getAllTechniciansQuery);
        var resources = technicians.Select(t => TechnicianResourceFromEntityAssembler.ToResourceFromEntity(t, 0.0m)).ToList();
        return this.PagedOk(resources, page, pageSize);
    }

    [HttpGet("{technicianId:int}")]
    [SwaggerOperation(
        Summary = "Get Technician by Id",
        Description = "Returns a technician by its unique identifier. Note: AverageRating is 0.0 by default in resource, use GET /{id}/average-rating for actual average.",
        OperationId = "GetTechnicianById")]
    [SwaggerResponse(StatusCodes.Status200OK, "Technician found", typeof(TechnicianResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Technician not found")]
    public async Task<IActionResult> GetTechnicianById(int technicianId)
    {
        var getTechnicianByIdQuery = new GetTechnicianByIdQuery(technicianId);
        var technician = await technicianQueryService.Handle(getTechnicianByIdQuery);
        if (technician is null)
        {
            return NotFound();
        }
        var getAverageRatingQuery = new GetTechnicianAverageRatingQuery(technicianId);
        var averageRating = await technicianQueryService.Handle(getAverageRatingQuery);

        var resource = TechnicianResourceFromEntityAssembler.ToResourceFromEntity(technician, (decimal)averageRating);
        return Ok(resource);
    }

    [HttpGet("{technicianId:int}/average-rating")]
    [SwaggerOperation(
        Summary = "Get Technician Average Rating",
        Description = "Returns the calculated average customer feedback rating for a specific technician.",
        OperationId = "GetTechnicianAverageRating")]
    [SwaggerResponse(StatusCodes.Status200OK, "Average rating found", typeof(decimal))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Technician not found")]
    public async Task<IActionResult> GetTechnicianAverageRating(int technicianId)
    {
        var getTechnicianByIdQuery = new GetTechnicianByIdQuery(technicianId);
        var technician = await technicianQueryService.Handle(getTechnicianByIdQuery);
        if (technician is null)
        {
            return NotFound();
        }

        var getAverageRatingQuery = new GetTechnicianAverageRatingQuery(technicianId);
        var averageRating = await technicianQueryService.Handle(getAverageRatingQuery);
        return Ok(averageRating);
    }

    /// <summary>Updates a technician's profile data (frontend: PUT /technicians/{id}).</summary>
    [HttpPut("{technicianId:int}")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Update Technician", OperationId = "UpdateTechnician")]
    public async Task<IActionResult> UpdateTechnician(int technicianId, [FromBody] UpdateTechnicianResource resource)
    {
        var technician = await techniciansService.Handle(new UpdateTechnicianCommand(technicianId, resource.Name,
            resource.Specialization, resource.Phone, resource.Email, resource.Availability));
        if (technician is null) return Problem404();
        return Ok(TechnicianResourceFromEntityAssembler.ToResourceFromEntity(technician, 0.0m));
    }

    /// <summary>Deletes a technician that has no active work.</summary>
    [HttpDelete("{technicianId:int}")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Delete Technician", OperationId = "DeleteTechnician")]
    public async Task<IActionResult> DeleteTechnician(int technicianId)
    {
        try
        {
            return await techniciansService.Handle(new DeleteTechnicianCommand(technicianId)) ? NoContent() : Problem404();
        }
        catch (InvalidOperationException ex)
        {
            return new ObjectResult(new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message }) { StatusCode = 409 };
        }
    }

    /// <summary>Links the technician to the IAM user they sign in as (gives that user the technician role in IAM).</summary>
    [HttpPut("{technicianId:int}/user")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Link Technician to IAM user", OperationId = "LinkTechnicianUser")]
    public async Task<IActionResult> LinkUser(int technicianId, [FromBody] LinkTechnicianUserResource resource)
    {
        try
        {
            var technician = await techniciansService.Handle(new LinkTechnicianUserCommand(technicianId, resource.UserId));
            if (technician is null) return Problem404();
            return Ok(TechnicianResourceFromEntityAssembler.ToResourceFromEntity(technician, 0.0m));
        }
        catch (InvalidOperationException ex)
        {
            return new ObjectResult(new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message }) { StatusCode = 409 };
        }
    }

    /// <summary>Resolves the technician linked to a user. Self, admin or service only (IAM uses it to issue the role).</summary>
    [HttpGet("by-user/{userId:int}")]
    [SwaggerOperation(Summary = "Get Technician by IAM user id", OperationId = "GetTechnicianByUser")]
    public async Task<IActionResult> GetTechnicianByUser(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;
        var technician = await technicianQueryService.Handle(new GetTechnicianByUserIdQuery(userId));
        if (technician is null) return Problem404();
        return Ok(TechnicianResourceFromEntityAssembler.ToResourceFromEntity(technician, 0.0m));
    }

    private static ObjectResult Problem404() =>
        new(new ProblemDetails { Status = 404, Title = "Not found", Detail = "Technician not found." }) { StatusCode = 404 };
}
