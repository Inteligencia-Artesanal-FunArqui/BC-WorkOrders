using MassTransit;
using MassTransit.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;
using OsitoPolar.WorkOrders.Service.Application.Internal.Portal;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL;
using Xunit;

namespace WorkOrders.Tests;

public class TechnicianPortalTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private ServiceProvider _sp = null!;
    private ITestHarness _harness = null!;
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    public async Task InitializeAsync()
    {
        _conn.Open();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<WorkOrdersDbContext>(o => o.UseSqlite(_conn));
        s.AddScoped<DbContext>(p => p.GetRequiredService<WorkOrdersDbContext>());
        s.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        s.AddScoped<IUnitOfWork, UnitOfWork>();
        s.AddSingleton<IEventBus, NoopBus>();
        s.AddScoped<IWorkOrderCommandService, WorkOrderCommandService>();
        s.AddSingleton<IEquipmentContextFacade, FakeEquipment>();
        s.AddScoped<TechnicianPortalService>();
        s.AddMassTransitTestHarness();
        _sp = s.BuildServiceProvider(true);
        using (var scope = _sp.CreateScope())
            await scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>().Database.EnsureCreatedAsync();
        _harness = _sp.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync() { await _harness.Stop(); await _sp.DisposeAsync(); _conn.Dispose(); }

    private sealed class NoopBus : IEventBus
    {
        public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IEvent => Task.CompletedTask;
    }

    private sealed class FakeEquipment : IEquipmentContextFacade
    {
        public Task<EquipmentDto?> GetEquipmentByIdAsync(int id) => Task.FromResult<EquipmentDto?>(new EquipmentDto(id, $"Fridge {id}", "Refrigerator", "Operational", 1));
        public Task<bool> EquipmentExistsAsync(int id) => Task.FromResult(true);
        public Task UpdateEquipmentStatusAsync(int id, string status) => Task.CompletedTask;
    }

    private async Task<(int tech, int other, int wo, int otherWo)> Seed(EWorkOrderStatus status = EWorkOrderStatus.Assigned, DateTimeOffset? when = null)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>();
        var t = new Technician("Ana", "Cold chain", "1", "a@x.com", "Available", 1) { UserId = 50 };
        var o = new Technician("Bob", "Cold chain", "2", "b@x.com", "Available", 1) { UserId = 51 };
        db.AddRange(t, o);
        await db.SaveChangesAsync();
        var wo = new WorkOrder("Fix", "d", "i", 7, EServiceType.Repair, "addr", EPriority.High, when ?? Now.AddHours(-1), "am");
        wo.AssignTechnician(t.Id);
        var theirs = new WorkOrder("Other", "d", "i", 8, EServiceType.Repair, "addr");
        theirs.AssignTechnician(o.Id);
        db.AddRange(wo, theirs);
        await db.SaveChangesAsync();
        if (status == EWorkOrderStatus.InProgress) { wo.UpdateStatus(EWorkOrderStatus.InProgress); await db.SaveChangesAsync(); }
        db.Add(new TechnicianInventoryItem(t.Id, "part", "Filter", "PT-1", 1, 4, "u"));
        db.Add(new TechnicianInventoryItem(t.Id, "tool", "Gauge", "TL-1", 2, 1, "u"));
        await db.SaveChangesAsync();
        return (t.Id, o.Id, wo.Id, theirs.Id);
    }

    private TechnicianPortalService Portal(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<TechnicianPortalService>();

    [Fact]
    public async Task Dashboard_CountsOnlyOwnOrders_AndListsToday()
    {
        var ids = await Seed();
        using var scope = _sp.CreateScope();
        var d = await Portal(scope).Dashboard(50, Now);
        Assert.Equal(ids.tech, d.Technician.Id);
        Assert.Equal(1, d.Counts["total"]);
        Assert.Equal(1, d.Counts["assigned"]);
        Assert.Single(d.Today);
    }

    [Fact]
    public async Task UnlinkedUser_IsForbidden()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Portal(scope).Dashboard(999, Now));
    }

    [Fact]
    public async Task WorkOrders_AreScopedToTechnician_FilteredByStatus_AndGetSeededChecklist()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var all = await Portal(scope).WorkOrders(50, null);
        var one = Assert.Single(all);
        Assert.NotEmpty(one.Checklist);
        Assert.Equal("Fridge 7", one.Equipment?.Name);
        Assert.Empty(await Portal(scope).WorkOrders(50, "in_progress"));
        Assert.Single(await Portal(scope).WorkOrders(50, "assigned"));
    }

    [Fact]
    public async Task Patch_StartsJob_AssignedToInProgress()
    {
        var ids = await Seed();
        using var scope = _sp.CreateScope();
        var v = await Portal(scope).Patch(50, ids.wo, new PortalPatch { Status = "in_progress" });
        Assert.Equal("in_progress", v.Status);
    }

    [Fact]
    public async Task Patch_CannotSkipToCompleted_FromAssigned()
    {
        var ids = await Seed();
        using var scope = _sp.CreateScope();
        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => Portal(scope).Patch(50, ids.wo, new PortalPatch { Status = "completed" }));
    }

    [Fact]
    public async Task Patch_CompleteRequiresFullChecklist_ThenSucceeds()
    {
        var ids = await Seed(EWorkOrderStatus.InProgress);
        using var scope = _sp.CreateScope();
        var portal = Portal(scope);
        await Assert.ThrowsAsync<InvalidOperationException>(() => portal.Patch(50, ids.wo, new PortalPatch { Status = "completed" }));
        var items = (await portal.WorkOrders(50, null)).Single().Checklist;
        var v = await portal.Patch(50, ids.wo, new PortalPatch
        {
            Status = "completed", TechnicianNotes = "done",
            Checklist = items.Select(i => new PortalChecklistPatch { Id = i.Id, Done = true }).ToList()
        });
        Assert.Equal("completed", v.Status);
        Assert.Equal("done", v.TechnicianNotes);
        Assert.All(v.Checklist, i => Assert.True(i.Done));
    }

    [Fact]
    public async Task Patch_OtherTechniciansOrder_IsNotFound()
    {
        var ids = await Seed();
        using var scope = _sp.CreateScope();
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Portal(scope).Patch(50, ids.otherWo, new PortalPatch { Status = "in_progress" }));
    }

    [Fact]
    public async Task Patch_UnknownChecklistItem_IsBadRequest()
    {
        var ids = await Seed();
        using var scope = _sp.CreateScope();
        await Assert.ThrowsAsync<ArgumentException>(() => Portal(scope).Patch(50, ids.wo,
            new PortalPatch { Checklist = new() { new PortalChecklistPatch { Id = 99999, Done = true } } }));
    }

    [Fact]
    public async Task Inventory_FlagsLowStock_OnlyOwn()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var inv = await Portal(scope).Inventory(50);
        Assert.Equal(2, inv.Count);
        Assert.True(inv.Single(i => i.Sku == "PT-1").LowStock);
        Assert.False(inv.Single(i => i.Sku == "TL-1").LowStock);
    }

    [Fact]
    public async Task History_ListsClosedOrders()
    {
        var ids = await Seed(EWorkOrderStatus.InProgress);
        using var scope = _sp.CreateScope();
        var portal = Portal(scope);
        Assert.Empty(await portal.History(50));
        var items = (await portal.WorkOrders(50, null)).Single().Checklist;
        await portal.Patch(50, ids.wo, new PortalPatch { Status = "completed", Checklist = items.Select(i => new PortalChecklistPatch { Id = i.Id, Done = true }).ToList() });
        Assert.Single(await portal.History(50));
    }

    [Fact]
    public async Task Equipment_ListsMachinesWithOpenOrders()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var eq = Assert.Single(await Portal(scope).Equipment(50));
        Assert.Equal(7, eq.Id);
        Assert.Equal(1, eq.OpenOrders);
    }
}
