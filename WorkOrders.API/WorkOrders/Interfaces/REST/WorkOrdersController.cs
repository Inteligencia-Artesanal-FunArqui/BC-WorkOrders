using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.WorkOrders.Service.Domain.Model.Queries;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Transform;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.WorkOrders.Service.Shared.Contracts;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Tokens.JWT.Services;

namespace OsitoPolar.WorkOrders.Service.Interfaces.REST;

/// <summary>
/// Controller for Work Order management endpoints.
/// Handles CRUD operations and status updates for work orders.
/// </summary>
[ApiController]
[Route("api/v1/work-orders")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Work Order Management Endpoints")]
public class WorkOrdersController(
    IWorkOrderCommandService workOrderCommandService,
    IWorkOrderQueryService workOrderQueryService,
    ITechnicianQueryService? technicianQueryService = null) : ControllerBase
{
    /// <summary>
    /// Creates a new Work Order.
    /// </summary>
    /// <param name="resource">The resource containing Work Order creation details.</param>
    /// <returns>The created Work Order resource.</returns>
    [HttpPost]
    [SwaggerOperation(
        Summary = "Create Work Order",
        Description = "Creates a new work order in the system.",
        OperationId = "CreateWorkOrder")]
    [SwaggerResponse(StatusCodes.Status201Created, "Work Order created", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "The work order could not be created")]
    public async Task<IActionResult> CreateWorkOrder([FromBody] CreateWorkOrderResource resource)
    {
        try
        {
            var createWorkOrderCommand = CreateWorkOrderCommandFromResourceAssembler.ToCommandFromResource(resource);
            var workOrder = await workOrderCommandService.Handle(createWorkOrderCommand);
            if (workOrder is null)
            {
                return BadRequest(new { message = "The work order could not be created" });
            }
            var createdResource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(workOrder);
            return CreatedAtAction(nameof(GetWorkOrderById), new { workOrderId = createdResource.Id }, createdResource);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Lists work orders. Filters: status (snake_case), assignedTechnicianId (alias of by-technician),
    /// equipmentId, serviceRequestId. Paging via page/pageSize with X-Total-Count.
    /// A caller with the technician role only ever sees the orders assigned to their linked technician.
    /// </summary>
    [HttpGet]
    [SwaggerOperation(
        Summary = "Get Work Orders",
        Description = "Returns work orders, optionally filtered, with X-Total-Count.",
        OperationId = "GetAllWorkOrders")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of work orders", typeof(IEnumerable<WorkOrderResource>))]
    public async Task<IActionResult> GetAllWorkOrders(
        [FromQuery] string? status, [FromQuery] int? assignedTechnicianId, [FromQuery] int? equipmentId,
        [FromQuery] int? serviceRequestId, [FromQuery] int? page, [FromQuery] int? pageSize)
    {
        var caller = HttpContext.GetCaller();
        if (caller != null && caller.Role.Equals(Roles.Technician, StringComparison.OrdinalIgnoreCase))
        {
            var mine = technicianQueryService == null ? null : await technicianQueryService.Handle(new GetTechnicianByUserIdQuery(caller.Id));
            if (mine == null) return this.PagedOk(new List<WorkOrderResource>(), page, pageSize);
            assignedTechnicianId = mine.Id;
        }

        var workOrders = (await workOrderQueryService.Handle(new GetAllWorkOrdersQuery())).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var key = SnakeCase.Key(status);
            workOrders = workOrders.Where(w => SnakeCase.Key(w.Status.ToString()) == key);
        }
        if (assignedTechnicianId.HasValue) workOrders = workOrders.Where(w => w.AssignedTechnicianId == assignedTechnicianId);
        if (equipmentId.HasValue) workOrders = workOrders.Where(w => w.EquipmentId == equipmentId);
        if (serviceRequestId.HasValue) workOrders = workOrders.Where(w => w.ServiceRequestId == serviceRequestId);

        var resources = workOrders.OrderByDescending(w => w.CreationTime).Select(WorkOrderResourceFromEntityAssembler.ToResourceFromEntity).ToList();
        return this.PagedOk(resources, page, pageSize);
    }

    /// <summary>Edits descriptive fields of an open work order (frontend: PUT /work-orders/{id}).</summary>
    [HttpPut("{workOrderId:int}")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Update Work Order", OperationId = "UpdateWorkOrder")]
    public async Task<IActionResult> UpdateWorkOrder(int workOrderId, [FromBody] UpdateWorkOrderResource resource)
    {
        var updated = await workOrderCommandService.Handle(new UpdateWorkOrderDetailsCommand(workOrderId, resource.Title,
            resource.Description, resource.IssueDetails, resource.ScheduledDate, resource.TimeSlot, resource.ServiceAddress, resource.TechnicianNotes));
        if (updated == null) return NotFoundProblem(workOrderId);
        return Ok(WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(updated));
    }

    /// <summary>Deletes a work order that never started (created) or was cancelled.</summary>
    [HttpDelete("{workOrderId:int}")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Delete Work Order", OperationId = "DeleteWorkOrder")]
    public async Task<IActionResult> DeleteWorkOrder(int workOrderId)
    {
        try
        {
            return await workOrderCommandService.Handle(new DeleteWorkOrderCommand(workOrderId))
                ? NoContent()
                : NotFoundProblem(workOrderId);
        }
        catch (InvalidOperationException ex)
        {
            return new ObjectResult(new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message }) { StatusCode = 409 };
        }
    }

    private static ObjectResult NotFoundProblem(int id) =>
        new(new ProblemDetails { Status = 404, Title = "Not found", Detail = $"Work Order with ID {id} not found" }) { StatusCode = 404 };

    /// <summary>
    /// Gets a Work Order by its ID.
    /// </summary>
    /// <param name="workOrderId">The ID of the Work Order.</param>
    /// <returns>The Work Order resource.</returns>
    [HttpGet("{workOrderId:int}")]
    [SwaggerOperation(
        Summary = "Get Work Order by Id",
        Description = "Returns a work order by its unique identifier.",
        OperationId = "GetWorkOrderById")]
    [SwaggerResponse(StatusCodes.Status200OK, "Work Order found", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Work Order not found")]
    public async Task<IActionResult> GetWorkOrderById(int workOrderId)
    {
        var getWorkOrderByIdQuery = new GetWorkOrderByIdQuery(workOrderId);
        var workOrder = await workOrderQueryService.Handle(getWorkOrderByIdQuery);
        if (workOrder is null)
        {
            return NotFound(new { message = $"Work Order with ID {workOrderId} not found" });
        }
        var resource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(workOrder);
        return Ok(resource);
    }

    /// <summary>
    /// Gets Work Orders by Service Request ID.
    /// </summary>
    /// <param name="serviceRequestId">The Service Request ID.</param>
    /// <returns>The Work Order resource associated with the service request.</returns>
    [HttpGet("by-service-request/{serviceRequestId:int}")]
    [SwaggerOperation(
        Summary = "Get Work Order by Service Request",
        Description = "Returns the work order associated with a specific service request.",
        OperationId = "GetWorkOrderByServiceRequest")]
    [SwaggerResponse(StatusCodes.Status200OK, "Work Order found", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Work Order not found")]
    public async Task<IActionResult> GetWorkOrderByServiceRequest(int serviceRequestId)
    {
        var query = new GetWorkOrderByServiceRequestIdQuery(serviceRequestId);
        var workOrder = await workOrderQueryService.Handle(query);
        if (workOrder is null)
        {
            return NotFound(new { message = $"Work Order for Service Request {serviceRequestId} not found" });
        }
        var resource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(workOrder);
        return Ok(resource);
    }

    /// <summary>
    /// Gets Work Orders by Equipment ID.
    /// </summary>
    /// <param name="equipmentId">The Equipment ID.</param>
    /// <returns>A list of Work Order resources for the equipment.</returns>
    [HttpGet("by-equipment/{equipmentId:int}")]
    [SwaggerOperation(
        Summary = "Get Work Orders by Equipment",
        Description = "Returns all work orders for a specific equipment.",
        OperationId = "GetWorkOrdersByEquipment")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of work orders", typeof(IEnumerable<WorkOrderResource>))]
    public async Task<IActionResult> GetWorkOrdersByEquipment(int equipmentId)
    {
        var query = new GetWorkOrdersByEquipmentIdQuery(equipmentId);
        var workOrders = await workOrderQueryService.Handle(query);
        var resources = workOrders.Select(WorkOrderResourceFromEntityAssembler.ToResourceFromEntity).ToList();
        return Ok(resources);
    }

    /// <summary>
    /// Gets Work Orders by Technician ID.
    /// </summary>
    /// <param name="technicianId">The Technician ID.</param>
    /// <returns>A list of Work Order resources assigned to the technician.</returns>
    [HttpGet("by-technician/{technicianId:int}")]
    [SwaggerOperation(
        Summary = "Get Work Orders by Technician",
        Description = "Returns all work orders assigned to a specific technician.",
        OperationId = "GetWorkOrdersByTechnician")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of work orders", typeof(IEnumerable<WorkOrderResource>))]
    public async Task<IActionResult> GetWorkOrdersByTechnician(int technicianId)
    {
        var query = new GetWorkOrdersByTechnicianIdQuery(technicianId);
        var workOrders = await workOrderQueryService.Handle(query);
        var resources = workOrders.Select(WorkOrderResourceFromEntityAssembler.ToResourceFromEntity).ToList();
        return Ok(resources);
    }

    /// <summary>
    /// Gets Work Orders by Status.
    /// </summary>
    /// <param name="status">The status to filter by (Pending, InProgress, Completed, Cancelled, etc.).</param>
    /// <returns>A list of Work Order resources with the specified status.</returns>
    [HttpGet("by-status/{status}")]
    [SwaggerOperation(
        Summary = "Get Work Orders by Status",
        Description = "Returns all work orders with a specific status.",
        OperationId = "GetWorkOrdersByStatus")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of work orders", typeof(IEnumerable<WorkOrderResource>))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid status value")]
    public async Task<IActionResult> GetWorkOrdersByStatus(string status)
    {
        if (!Enum.TryParse<EWorkOrderStatus>(status, ignoreCase: true, out var parsedStatus))
        {
            return BadRequest(new { message = $"Invalid status value: {status}. Valid values are: {string.Join(", ", Enum.GetNames<EWorkOrderStatus>())}" });
        }
        var query = new GetWorkOrdersByStatusQuery(parsedStatus);
        var workOrders = await workOrderQueryService.Handle(query);
        var resources = workOrders.Select(WorkOrderResourceFromEntityAssembler.ToResourceFromEntity).ToList();
        return Ok(resources);
    }

    /// <summary>
    /// Updates the status of a Work Order.
    /// </summary>
    /// <param name="workOrderId">The ID of the Work Order.</param>
    /// <param name="resource">The resource containing the new status.</param>
    /// <returns>The updated Work Order resource.</returns>
    [HttpPut("{workOrderId:int}/status")]
    [SwaggerOperation(
        Summary = "Update Work Order Status",
        Description = "Updates the status of a work order.",
        OperationId = "UpdateWorkOrderStatus")]
    [SwaggerResponse(StatusCodes.Status200OK, "Work Order status updated", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid status or transition")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Work Order not found")]
    public async Task<IActionResult> UpdateWorkOrderStatus(int workOrderId, [FromBody] UpdateWorkOrderStatusResource resource)
    {
        try
        {
            var command = UpdateWorkOrderStatusCommandFromResourceAssembler.ToCommandFromResource(workOrderId, resource);
            var updatedWorkOrder = await workOrderCommandService.Handle(command);
            if (updatedWorkOrder == null)
            {
                return NotFound(new { message = $"Work Order with ID {workOrderId} not found" });
            }
            var updatedResource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(updatedWorkOrder);
            return Ok(updatedResource);
        }
        catch (OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The work order was modified concurrently. Reload and retry." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Assigns a technician to a Work Order.
    /// </summary>
    /// <param name="workOrderId">The ID of the Work Order.</param>
    /// <param name="resource">The resource containing the technician ID.</param>
    /// <returns>The updated Work Order resource.</returns>
    [HttpPut("{workOrderId:int}/assign-technician")]
    [HttpPut("{workOrderId:int}/technician")]
    [SwaggerOperation(
        Summary = "Assign Technician to Work Order",
        Description = "Assigns a technician to a work order.",
        OperationId = "AssignTechnicianToWorkOrder")]
    [SwaggerResponse(StatusCodes.Status200OK, "Technician assigned", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Work Order not found")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request")]
    public async Task<IActionResult> AssignTechnician(int workOrderId, [FromBody] AssignTechnicianResource resource)
    {
        try
        {
            var command = new AssignTechnicianToWorkOrderCommand(workOrderId, resource.TechnicianId);
            var updatedWorkOrder = await workOrderCommandService.Handle(command);
            if (updatedWorkOrder == null)
            {
                return NotFound(new { message = $"Work Order with ID {workOrderId} not found" });
            }
            var updatedResource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(updatedWorkOrder);
            return Ok(updatedResource);
        }
        catch (OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The work order was modified concurrently. Reload and retry." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Adds resolution details to a Work Order.
    /// </summary>
    /// <param name="workOrderId">The ID of the Work Order.</param>
    /// <param name="resource">The resource containing resolution details.</param>
    /// <returns>The updated Work Order resource.</returns>
    [HttpPut("{workOrderId:int}/resolution")]
    [SwaggerOperation(
        Summary = "Add Work Order Resolution Details",
        Description = "Adds resolution details to a work order.",
        OperationId = "AddWorkOrderResolutionDetails")]
    [SwaggerResponse(StatusCodes.Status200OK, "Resolution details added", typeof(WorkOrderResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Work Order not found")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request")]
    public async Task<IActionResult> AddResolutionDetails(int workOrderId, [FromBody] AddResolutionDetailsResource resource)
    {
        try
        {
            var command = new AddWorkOrderResolutionDetailsCommand(
                workOrderId,
                resource.ResolutionDetails,
                resource.TechnicianNotes ?? string.Empty,
                resource.Cost
            );
            var updatedWorkOrder = await workOrderCommandService.Handle(command);
            if (updatedWorkOrder == null)
            {
                return NotFound(new { message = $"Work Order with ID {workOrderId} not found" });
            }
            var updatedResource = WorkOrderResourceFromEntityAssembler.ToResourceFromEntity(updatedWorkOrder);
            return Ok(updatedResource);
        }
        catch (OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The work order was modified concurrently. Reload and retry." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

/// <summary>
/// Resource for adding resolution details to a work order.
/// </summary>
public record AddResolutionDetailsResource(
    string ResolutionDetails,
    string? TechnicianNotes,
    decimal? Cost
);
