using Microsoft.EntityFrameworkCore;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Shared.Contracts;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions;
using OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.WorkOrders.Service.Application.Internal.Portal;

public record PortalEquipmentRef(int Id, string Name, string? Type, string? Status);
public record PortalChecklistItem(int Id, string Label, bool Done);
public record PortalTechnicianRef(int Id, string Name, string Specialization, string Availability);

public class PortalWorkOrderView
{
    public int Id { get; init; }
    public string WorkOrderNumber { get; init; } = "";
    public int? ServiceRequestId { get; init; }
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string IssueDetails { get; init; } = "";
    public string Status { get; init; } = "";
    public string Priority { get; init; } = "";
    public DateTimeOffset CreationTime { get; init; }
    public DateTimeOffset? ScheduledDate { get; init; }
    public string TimeSlot { get; init; } = "";
    public string ServiceAddress { get; init; } = "";
    public DateTimeOffset? ActualCompletionDate { get; init; }
    public string ResolutionDetails { get; init; } = "";
    public string TechnicianNotes { get; init; } = "";
    public int EquipmentId { get; init; }
    public string ServiceType { get; init; } = "";
    public int? AssignedTechnicianId { get; init; }
    public List<PortalChecklistItem> Checklist { get; init; } = new();
    public PortalEquipmentRef? Equipment { get; init; }
}

public record PortalDashboard(PortalTechnicianRef Technician, decimal Rating, Dictionary<string, int> Counts,
    List<PortalWorkOrderView> Today, int CompletedThisMonth, PortalWorkOrderView? NextVisit);

public record PortalEquipmentView(int Id, string Name, string? Type, string? Status, int OpenOrders, DateTimeOffset? LastServiceDate);

public record PortalInventoryView(int Id, int TechnicianId, string Kind, string Name, string Sku, decimal Quantity,
    decimal MinQuantity, string Unit, bool LowStock);

public class PortalChecklistPatch
{
    public int Id { get; set; }
    public bool Done { get; set; }
}

public class PortalPatch
{
    public string? Status { get; set; }
    public string? TechnicianNotes { get; set; }
    public string? ResolutionDetails { get; set; }
    public List<PortalChecklistPatch>? Checklist { get; set; }
}

/// <summary>
/// Everything under /technician/me: always scoped to the technician linked to the caller's user id.
/// Status changes go through the work order command service so the B2 transition table and events apply.
/// </summary>
public class TechnicianPortalService(
    WorkOrdersDbContext db,
    IWorkOrderCommandService commands,
    IEquipmentContextFacade equipment)
{
    private static readonly EWorkOrderStatus[] Open = { EWorkOrderStatus.Assigned, EWorkOrderStatus.InProgress, EWorkOrderStatus.OnHold };
    private static readonly EWorkOrderStatus[] Closed = { EWorkOrderStatus.Completed, EWorkOrderStatus.Resolved, EWorkOrderStatus.Cancelled };

    // What a technician may do from each status (resolved/cancelled/completed are terminal on this side).
    private static readonly Dictionary<EWorkOrderStatus, EWorkOrderStatus[]> TechMoves = new()
    {
        [EWorkOrderStatus.Assigned] = new[] { EWorkOrderStatus.InProgress },
        [EWorkOrderStatus.OnHold] = new[] { EWorkOrderStatus.InProgress },
        [EWorkOrderStatus.InProgress] = new[] { EWorkOrderStatus.OnHold, EWorkOrderStatus.Completed },
    };

    private static readonly Dictionary<string, string[]> Steps = new()
    {
        ["maintenance"] = new[] { "Revisar el estado general del equipo", "Limpiar condensador y evaporador", "Verificar sellos y puertas", "Medir temperatura y consumo", "Registrar lecturas finales" },
        ["repair"] = new[] { "Diagnosticar la falla reportada", "Aislar el equipo y asegurar la mercadería", "Reemplazar el componente dañado", "Probar el ciclo de enfriamiento", "Confirmar con el cliente" },
        ["installation"] = new[] { "Verificar espacio y conexión eléctrica", "Instalar y nivelar el equipo", "Cargar refrigerante y probar fugas", "Calibrar el termostato", "Capacitar al cliente" },
        ["inspection"] = new[] { "Revisar el historial del equipo", "Medir temperatura interna", "Medir consumo eléctrico", "Inspeccionar el compresor", "Redactar el informe" },
        ["emergency"] = new[] { "Evaluar la falla en sitio", "Proteger la mercadería almacenada", "Aplicar la reparación de contingencia", "Verificar la temperatura estable", "Programar seguimiento" },
    };

    private static string[] StepsFor(EServiceType type) => type switch
    {
        EServiceType.CorrectiveMaintenance or EServiceType.Repair => Steps["repair"],
        EServiceType.Installation => Steps["installation"],
        EServiceType.Diagnostic or EServiceType.Inspection => Steps["inspection"],
        EServiceType.Emergency => Steps["emergency"],
        _ => Steps["maintenance"],
    };

    private async Task<Technician> Me(int userId) =>
        await db.Set<Technician>().FirstOrDefaultAsync(t => t.UserId == userId)
        ?? throw new UnauthorizedAccessException("This account is not linked to a technician.");

    private IQueryable<WorkOrder> Mine(int technicianId) =>
        db.Set<WorkOrder>().Where(w => w.AssignedTechnicianId == technicianId);

    private async Task<List<WorkOrderChecklistItem>> EnsureChecklist(WorkOrder wo)
    {
        var items = await db.Set<WorkOrderChecklistItem>().Where(i => i.WorkOrderId == wo.Id).OrderBy(i => i.SortOrder).ToListAsync();
        if (items.Count > 0) return items;
        items = StepsFor(wo.ServiceType).Select((label, i) => new WorkOrderChecklistItem(wo.Id, label, i)).ToList();
        db.AddRange(items);
        await db.SaveChangesAsync();
        return items;
    }

    private async Task<PortalEquipmentRef?> EquipmentRef(int equipmentId)
    {
        try
        {
            var e = await equipment.GetEquipmentByIdAsync(equipmentId);
            return e == null ? null : new PortalEquipmentRef(e.Id, e.Name, e.Type, e.Status);
        }
        catch (Exception)
        {
            return new PortalEquipmentRef(equipmentId, $"Equipment {equipmentId}", null, null); // best effort enrichment
        }
    }

    private async Task<PortalWorkOrderView> View(WorkOrder w)
    {
        var items = await EnsureChecklist(w);
        return new PortalWorkOrderView
        {
            Id = w.Id, WorkOrderNumber = w.WorkOrderNumber, ServiceRequestId = w.ServiceRequestId, Title = w.Title,
            Description = w.Description, IssueDetails = w.IssueDetails, Status = SnakeCase.Of(w.Status), Priority = SnakeCase.Of(w.Priority),
            CreationTime = w.CreationTime, ScheduledDate = w.ScheduledDate, TimeSlot = w.TimeSlot, ServiceAddress = w.ServiceAddress,
            ActualCompletionDate = w.ActualCompletionDate, ResolutionDetails = w.ResolutionDetails, TechnicianNotes = w.TechnicianNotes,
            EquipmentId = w.EquipmentId, ServiceType = w.ServiceType.ToString(), AssignedTechnicianId = w.AssignedTechnicianId,
            Checklist = items.Select(i => new PortalChecklistItem(i.Id, i.Label, i.Done)).ToList(),
            Equipment = await EquipmentRef(w.EquipmentId)
        };
    }

    private static DateTimeOffset When(WorkOrder w) => w.ScheduledDate ?? w.CreationTime;

    public async Task<PortalDashboard> Dashboard(int userId, DateTimeOffset now)
    {
        var tech = await Me(userId);
        var orders = await Mine(tech.Id).ToListAsync();
        var counts = new Dictionary<string, int> { ["total"] = orders.Count };
        foreach (var s in new[] { EWorkOrderStatus.Assigned, EWorkOrderStatus.InProgress, EWorkOrderStatus.OnHold, EWorkOrderStatus.Cancelled })
            counts[SnakeCase.Of(s)] = orders.Count(o => o.Status == s);
        counts["completed"] = orders.Count(o => o.Status is EWorkOrderStatus.Completed or EWorkOrderStatus.Resolved);

        var endOfToday = new DateTimeOffset(now.UtcDateTime.Date.AddDays(1).AddTicks(-1), TimeSpan.Zero);
        // "today" = open work due by the end of today (overdue stays visible)
        var today = orders.Where(o => Open.Contains(o.Status) && o.ScheduledDate != null && o.ScheduledDate <= endOfToday).OrderBy(When).ToList();
        var next = orders.Where(o => o.Status == EWorkOrderStatus.Assigned && o.ScheduledDate > now).OrderBy(When).FirstOrDefault();
        var monthKey = now.ToString("yyyy-MM");
        var completedThisMonth = orders.Count(o => o.Status is EWorkOrderStatus.Completed or EWorkOrderStatus.Resolved
            && o.ActualCompletionDate?.ToString("yyyy-MM") == monthKey);

        var todayViews = new List<PortalWorkOrderView>();
        foreach (var w in today) todayViews.Add(await View(w));
        return new PortalDashboard(new PortalTechnicianRef(tech.Id, tech.Name, tech.Specialization, tech.Availability), tech.Rating, counts,
            todayViews, completedThisMonth, next == null ? null : await View(next));
    }

    public async Task<List<PortalWorkOrderView>> WorkOrders(int userId, string? status)
    {
        var tech = await Me(userId);
        var orders = await Mine(tech.Id).ToListAsync();
        var key = SnakeCase.Key(status);
        if (!string.IsNullOrEmpty(key) && key != "all") orders = orders.Where(o => SnakeCase.Key(o.Status.ToString()) == key).ToList();
        var views = new List<PortalWorkOrderView>();
        foreach (var w in orders.OrderBy(When)) views.Add(await View(w));
        return views;
    }

    public async Task<PortalWorkOrderView> Patch(int userId, int workOrderId, PortalPatch patch)
    {
        var tech = await Me(userId);
        // someone else's order is "not found" on purpose: no id leaks across technicians
        var wo = await Mine(tech.Id).FirstOrDefaultAsync(w => w.Id == workOrderId)
            ?? throw new KeyNotFoundException("Work order not found.");
        var items = await EnsureChecklist(wo);
        if (Closed.Contains(wo.Status)) throw new InvalidOperationException("The work order is already closed.");

        EWorkOrderStatus? to = null;
        if (!string.IsNullOrWhiteSpace(patch.Status))
        {
            to = Enum.GetValues<EWorkOrderStatus>().Cast<EWorkOrderStatus?>()
                .FirstOrDefault(s => SnakeCase.Key(s.ToString()) == SnakeCase.Key(patch.Status))
                ?? throw new ArgumentException("Invalid status.");
            if (to != wo.Status && !(TechMoves.TryGetValue(wo.Status, out var allowed) && allowed.Contains(to.Value)))
                throw new InvalidStatusTransitionException("WorkOrder", wo.Status.ToString(), to.Value.ToString());
        }

        var done = items.ToDictionary(i => i.Id, i => i.Done);
        foreach (var c in patch.Checklist ?? new())
        {
            if (!done.ContainsKey(c.Id)) throw new ArgumentException("Invalid checklist item.");
            done[c.Id] = c.Done;
        }
        if (to == EWorkOrderStatus.Completed && done.Values.Any(d => !d))
            throw new InvalidOperationException("Complete the checklist before finishing.");

        // validated everything first, now mutate (a failed PATCH never leaves a half-applied order)
        foreach (var i in items) i.Done = done[i.Id];
        if (patch.TechnicianNotes != null) wo.SetTechnicianNotes(patch.TechnicianNotes);
        if (!string.IsNullOrWhiteSpace(patch.ResolutionDetails)) wo.SetResolutionText(patch.ResolutionDetails.Trim());
        await db.SaveChangesAsync();

        if (to.HasValue && to != wo.Status)
            await commands.Handle(new UpdateWorkOrderStatusCommand(wo.Id, to.Value));

        return await View(wo);
    }

    public async Task<List<PortalEquipmentView>> Equipment(int userId)
    {
        var tech = await Me(userId);
        var orders = await Mine(tech.Id).ToListAsync();
        var result = new List<PortalEquipmentView>();
        foreach (var g in orders.GroupBy(o => o.EquipmentId))
        {
            var e = await EquipmentRef(g.Key);
            var last = g.Where(o => o.ActualCompletionDate != null).Max(o => o.ActualCompletionDate);
            result.Add(new PortalEquipmentView(g.Key, e?.Name ?? $"Equipment {g.Key}", e?.Type, e?.Status,
                g.Count(o => Open.Contains(o.Status)), last));
        }
        return result;
    }

    public async Task<List<PortalInventoryView>> Inventory(int userId)
    {
        var tech = await Me(userId);
        var rows = await db.Set<TechnicianInventoryItem>().Where(i => i.TechnicianId == tech.Id).OrderBy(i => i.Id).ToListAsync();
        return rows.Select(i => new PortalInventoryView(i.Id, i.TechnicianId, i.Kind, i.Name, i.Sku, i.Quantity, i.MinQuantity, i.Unit, i.Quantity < i.MinQuantity)).ToList();
    }

    public async Task<List<PortalWorkOrderView>> History(int userId)
    {
        var tech = await Me(userId);
        var closed = (await Mine(tech.Id).ToListAsync()).Where(o => Closed.Contains(o.Status))
            .OrderByDescending(o => o.ActualCompletionDate ?? When(o)).ToList();
        var views = new List<PortalWorkOrderView>();
        foreach (var w in closed) views.Add(await View(w));
        return views;
    }
}
