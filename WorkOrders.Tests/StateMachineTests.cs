using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.WorkOrders.Service.Application.EventHandlers;
using OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.Commands;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Interfaces.REST;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Exceptions;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using Xunit;
using static OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects.EWorkOrderStatus;

namespace WorkOrders.Tests;

public class StateMachineTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private ServiceProvider _sp = null!;
    private ITestHarness _harness = null!;

    public async Task InitializeAsync()
    {
        _conn.Open();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<WorkOrdersDbContext>(o => o.UseSqlite(_conn));
        s.AddScoped<DbContext>(p => p.GetRequiredService<WorkOrdersDbContext>());
        s.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        s.AddScoped<IUnitOfWork, UnitOfWork>();
        s.AddScoped<IInbox, EfInbox>();
        s.AddSingleton<IEventBus, NoopBus>();
        s.AddScoped<IWorkOrderCommandService, WorkOrderCommandService>();
        s.AddMassTransitTestHarness(x =>
        {
            x.AddConsumer<ServiceRequestAcceptedEventConsumer>();
            x.AddConsumer<TechnicianAssignedToServiceRequestEventConsumer>();
        });
        _sp = s.BuildServiceProvider(true);
        using (var scope = _sp.CreateScope())
            await scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>().Database.EnsureCreatedAsync();
        _harness = _sp.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync()
    {
        await _harness.Stop();
        await _sp.DisposeAsync();
        _conn.Dispose();
    }

    private sealed class NoopBus : IEventBus
    {
        public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IEvent => Task.CompletedTask;
    }

    private static WorkOrder NewWo(int? sr = 10) =>
        new(sr, "t", "d", "i", 1, EServiceType.CorrectiveMaintenance, EPriority.Medium, null, "", "addr");

    private async Task<int> Seed(EWorkOrderStatus status, int? sr = 10)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>();
        var wo = NewWo(sr);
        if (status != Created) { wo.AssignTechnician(3); }
        db.Add(wo);
        await db.SaveChangesAsync();
        if (status is InProgress or OnHold or Resolved or Completed or Cancelled)
        {
            // walk the legal path to reach the state
            foreach (var step in Path(status)) wo.UpdateStatus(step);
            await db.SaveChangesAsync();
        }
        return wo.Id;
    }

    private static EWorkOrderStatus[] Path(EWorkOrderStatus target) => target switch
    {
        InProgress => new[] { InProgress },
        OnHold => new[] { OnHold },
        Resolved => new[] { InProgress, Resolved },
        Completed => new[] { InProgress, Resolved, Completed },
        Cancelled => new[] { Cancelled },
        _ => Array.Empty<EWorkOrderStatus>()
    };

    // ---------- transition table ----------

    [Theory]
    [InlineData(Created, Assigned)]
    [InlineData(Created, Cancelled)]
    [InlineData(Assigned, InProgress)]
    [InlineData(Assigned, Cancelled)]
    [InlineData(InProgress, OnHold)]
    [InlineData(InProgress, Resolved)]
    [InlineData(OnHold, InProgress)]
    [InlineData(Resolved, Completed)]
    public void LegalTransitions_Allowed(EWorkOrderStatus from, EWorkOrderStatus to) =>
        Assert.True(WorkOrder.CanTransition(from, to));

    [Theory]
    [InlineData(Cancelled, InProgress)]
    [InlineData(Completed, InProgress)]
    [InlineData(Completed, Resolved)]
    [InlineData(Resolved, InProgress)]
    [InlineData(Created, Resolved)]
    [InlineData(Created, Completed)]
    [InlineData(OnHold, Resolved)]
    public void IllegalTransitions_Rejected(EWorkOrderStatus from, EWorkOrderStatus to) =>
        Assert.False(WorkOrder.CanTransition(from, to));

    [Fact]
    public void IllegalTransition_ThrowsDomainException()
    {
        var wo = NewWo();
        Assert.Throws<InvalidStatusTransitionException>(() => wo.UpdateStatus(Resolved));
    }

    [Fact]
    public void SameStatus_IsNoOp()
    {
        var wo = NewWo();
        wo.UpdateStatus(Created);
        Assert.Equal(Created, wo.Status);
    }

    // ---------- events ----------

    [Fact]
    public async Task Resolved_PublishesCompletedEventExactlyOnce_EvenWhenRepeatedOrCompleted()
    {
        var id = await Seed(InProgress);
        for (var i = 0; i < 2; i++)
            await Run(svc => svc.Handle(new UpdateWorkOrderStatusCommand(id, Resolved)));
        await Run(svc => svc.Handle(new UpdateWorkOrderStatusCommand(id, Completed)));

        var events = new List<IPublishedMessage<WorkOrderCompletedEvent>>();
        await foreach (var m in _harness.Published.SelectAsync<WorkOrderCompletedEvent>()) events.Add(m);
        Assert.Single(events);
        Assert.Equal("Resolved", events[0].Context.Message.FinalStatus);
        Assert.Equal(10, events[0].Context.Message.ServiceRequestId);
    }

    [Fact]
    public async Task AddResolutionDetails_PublishesCompletedEventOnce()
    {
        var id = await Seed(InProgress);
        await Run(svc => svc.Handle(new AddWorkOrderResolutionDetailsCommand(id, "fixed", "n", 120m)));
        await Run(svc => svc.Handle(new UpdateWorkOrderStatusCommand(id, Resolved)));
        Assert.Equal(1, await _harness.Published.SelectAsync<WorkOrderCompletedEvent>().Count());
    }

    [Fact]
    public async Task IllegalTransitionThroughService_Throws_AndPublishesNothing()
    {
        var id = await Seed(Created);
        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            Run(svc => svc.Handle(new UpdateWorkOrderStatusCommand(id, Completed))));
        Assert.Equal(0, await _harness.Published.SelectAsync<WorkOrderCompletedEvent>().Count());
    }

    private async Task Run(Func<IWorkOrderCommandService, Task> f)
    {
        using var scope = _sp.CreateScope();
        await f(scope.ServiceProvider.GetRequiredService<IWorkOrderCommandService>());
    }

    // ---------- controller mapping ----------

    [Fact]
    public async Task Controller_MapsIllegalTransition_To409()
    {
        var c = new WorkOrdersController(new ThrowingService(new InvalidStatusTransitionException("WorkOrder", "Created", "Completed")), null!);
        var r = await c.UpdateWorkOrderStatus(1, new UpdateWorkOrderStatusResource { NewStatus = Completed });
        Assert.Equal(409, (r as ObjectResult)?.StatusCode);
    }

    [Fact]
    public async Task Controller_MapsConcurrencyConflict_To409()
    {
        var c = new WorkOrdersController(new ThrowingService(new DbUpdateConcurrencyException()), null!);
        var r = await c.UpdateWorkOrderStatus(1, new UpdateWorkOrderStatusResource { NewStatus = Completed });
        Assert.Equal(409, (r as ObjectResult)?.StatusCode);
    }

    private sealed class ThrowingService(Exception ex) : IWorkOrderCommandService
    {
        public Task<WorkOrder?> Handle(CreateWorkOrderCommand command) => throw ex;
        public Task<WorkOrder?> Handle(UpdateWorkOrderStatusCommand command) => throw ex;
        public Task<WorkOrder?> Handle(AssignTechnicianToWorkOrderCommand command) => throw ex;
        public Task<WorkOrder?> Handle(AddWorkOrderResolutionDetailsCommand command) => throw ex;
        public Task<WorkOrder?> Handle(UpdateWorkOrderDetailsCommand command) => throw ex;
        public Task<bool> Handle(DeleteWorkOrderCommand command) => throw ex;
    }

    // ---------- concurrency ----------

    [Fact]
    public async Task TwoConcurrentStatusWrites_SecondOneConflicts()
    {
        var id = await Seed(InProgress);
        var opts = new DbContextOptionsBuilder<WorkOrdersDbContext>().UseSqlite(_conn).Options;
        using var a = new WorkOrdersDbContext(opts);
        using var b = new WorkOrdersDbContext(opts);
        var wa = await a.Set<WorkOrder>().FirstAsync(w => w.Id == id);
        var wb = await b.Set<WorkOrder>().FirstAsync(w => w.Id == id);
        wa.UpdateStatus(OnHold);
        wb.UpdateStatus(Resolved);
        await a.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    // ---------- consumers ----------

    [Fact]
    public async Task ServiceRequestAccepted_DeliveredTwice_CreatesOneWorkOrder()
    {
        var ev = new ServiceRequestAcceptedEvent
        {
            ServiceRequestId = 77, ProviderId = 3, ClientId = 4, EquipmentId = 5, Title = "t", Description = "d",
            IssueDetails = "i", ServiceType = "CorrectiveMaintenance", Priority = "High", ServiceAddress = "a"
        };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<ServiceRequestAcceptedEvent>(2);
        using var scope = _sp.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>().Set<WorkOrder>().CountAsync(w => w.ServiceRequestId == 77));
    }

    [Fact]
    public async Task TechnicianAssigned_DeliveredTwice_RecordedOnce()
    {
        var id = await Seed(Created, sr: 88);
        var ev = new TechnicianAssignedToServiceRequestEvent { ServiceRequestId = 88, TechnicianId = 9 };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<TechnicianAssignedToServiceRequestEvent>(2);
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>();
        Assert.Equal(9, (await db.Set<WorkOrder>().FirstAsync(w => w.Id == id)).AssignedTechnicianId);
        Assert.Equal(1, await db.Set<ProcessedMessage>().CountAsync(m => m.Consumer == "TechnicianAssigned"));
    }

    private async Task WaitConsumed<T>(int count) where T : class
    {
        for (var i = 0; i < 50; i++)
        {
            var n = 0;
            await foreach (var _ in _harness.Consumed.SelectAsync<T>()) n++;
            if (n >= count) { await Task.Delay(150); return; }
            await Task.Delay(100);
        }
    }
}
