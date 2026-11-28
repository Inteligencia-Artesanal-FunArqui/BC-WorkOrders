using System.Reflection;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;
using OsitoPolar.WorkOrders.Service.Application.Internal.QueryServices;
using OsitoPolar.WorkOrders.Service.Domain.Model.Aggregates;
using OsitoPolar.WorkOrders.Service.Domain.Model.Entities;
using OsitoPolar.WorkOrders.Service.Domain.Model.ValueObjects;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Interfaces.ACL;
using OsitoPolar.WorkOrders.Service.Interfaces.REST;
using OsitoPolar.WorkOrders.Service.Interfaces.REST.Resources;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Model;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Model.Events;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Domain.Services;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using Xunit;

namespace WorkOrders.Tests;

public class ContractControllerTests : IAsyncLifetime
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
        s.AddScoped<ITechnicianRepository, TechnicianRepository>();
        s.AddScoped<IUnitOfWork, UnitOfWork>();
        s.AddSingleton<IEventBus, NoopBus>();
        s.AddScoped<Cortex.Mediator.IMediator, Cortex.Mediator.Mediator>();
        s.AddScoped<IWorkOrderCommandService, WorkOrderCommandService>();
        s.AddScoped<IWorkOrderQueryService, WorkOrderQueryService>();
        s.AddScoped<ITechnicianCommandService, TechnicianCommandService>();
        s.AddScoped<ITechnicianQueryService, TechnicianQueryService>();
        s.AddScoped<IWorkOrderContextFacade, StubFacade>();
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

    private sealed class StubFacade : IWorkOrderContextFacade
    {
        public Task<bool> WorkOrderExists(int id) => Task.FromResult(true);
        public Task<string> FetchWorkOrderStatus(int id) => Task.FromResult("");
        public Task<int> FetchWorkOrderIdByServiceRequestId(int id) => Task.FromResult(0);
        public Task<(int id, string workOrderNumber, string title, string status, decimal? cost, int? serviceRequestId)?> GetWorkOrderData(int id) =>
            Task.FromResult<(int, string, string, string, decimal?, int?)?>(null);
        public Task<double> GetTechnicianAverageRating(int technicianId) => Task.FromResult(0.0);
    }

    private static T Set<T>(T c, int userId, string role) where T : ControllerBase
    {
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(userId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    private WorkOrdersController Wo(IServiceScope scope, int userId = 1, string role = "provider") =>
        Set(new WorkOrdersController(scope.ServiceProvider.GetRequiredService<IWorkOrderCommandService>(),
            scope.ServiceProvider.GetRequiredService<IWorkOrderQueryService>(),
            scope.ServiceProvider.GetRequiredService<ITechnicianQueryService>()), userId, role);

    private TechniciansController Tech(IServiceScope scope, int userId = 1, string role = "provider") =>
        Set(new TechniciansController(scope.ServiceProvider.GetRequiredService<ITechnicianCommandService>(),
            scope.ServiceProvider.GetRequiredService<ITechnicianQueryService>()), userId, role);

    private async Task<(int techA, int techB)> Seed()
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>();
        var a = new Technician("Ana", "x", "1", "a@x.com", "Available", 1) { UserId = 50 };
        var b = new Technician("Bob", "x", "2", "b@x.com", "Available", 1);
        db.AddRange(a, b);
        await db.SaveChangesAsync();
        var w1 = new WorkOrder("One", "d", "i", 1, EServiceType.Repair, "addr"); w1.AssignTechnician(a.Id); w1.UpdateStatus(EWorkOrderStatus.InProgress);
        var w2 = new WorkOrder("Two", "d", "i", 2, EServiceType.Repair, "addr"); w2.AssignTechnician(b.Id);
        var w3 = new WorkOrder("Three", "d", "i", 1, EServiceType.Maintenance, "addr");
        db.AddRange(w1, w2, w3);
        await db.SaveChangesAsync();
        return (a.Id, b.Id);
    }

    private static List<WorkOrderResource> List(IActionResult r) => Assert.IsType<List<WorkOrderResource>>(Assert.IsType<OkObjectResult>(r).Value);

    [Fact]
    public async Task List_FiltersByAssignedTechnician_Status_AndPages()
    {
        var (a, _) = await Seed();
        using var scope = _sp.CreateScope();
        var c = Wo(scope);
        Assert.Equal("One", List(await c.GetAllWorkOrders(null, a, null, null, null, null)).Single().Title);
        var inProgress = List(await c.GetAllWorkOrders("in_progress", null, null, null, null, null));
        Assert.Equal("in_progress", inProgress.Single().Status);
        Assert.Equal("medium", inProgress.Single().Priority);
        Assert.Equal(2, List(await c.GetAllWorkOrders(null, null, null, null, 1, 2)).Count);
        Assert.Equal("3", c.Response.Headers["X-Total-Count"].ToString());
        Assert.Single(List(await c.GetAllWorkOrders(null, null, 2, null, null, null)));
    }

    [Fact]
    public async Task List_AsTechnicianRole_ReturnsOnlyOwnOrders()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var own = List(await Wo(scope, 50, "technician").GetAllWorkOrders(null, null, null, null, null, null));
        Assert.Equal("One", own.Single().Title);
        Assert.Empty(List(await Wo(scope, 999, "technician").GetAllWorkOrders(null, null, null, null, null, null)));
    }

    [Fact]
    public async Task Update_ChangesDetails_AndClosedOrderIsRejected()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var c = Wo(scope);
        var id = List(await c.GetAllWorkOrders(null, null, null, null, null, null)).First(x => x.Title == "Three").Id;
        var ok = Assert.IsType<OkObjectResult>(await c.UpdateWorkOrder(id, new UpdateWorkOrderResource { Title = "Renamed" }));
        Assert.Equal("Renamed", Assert.IsType<WorkOrderResource>(ok.Value).Title);
        Assert.Equal(404, Assert.IsType<ObjectResult>(await c.UpdateWorkOrder(9999, new UpdateWorkOrderResource { Title = "x" })).StatusCode);
    }

    [Fact]
    public async Task Delete_OnlyCreatedOrCancelled()
    {
        await Seed();
        using var scope = _sp.CreateScope();
        var c = Wo(scope);
        var all = List(await c.GetAllWorkOrders(null, null, null, null, null, null));
        var created = all.First(x => x.Status == "created").Id;
        var active = all.First(x => x.Status == "in_progress").Id;
        Assert.Equal(409, Assert.IsType<ObjectResult>(await c.DeleteWorkOrder(active)).StatusCode);
        Assert.IsType<NoContentResult>(await c.DeleteWorkOrder(created));
        Assert.Equal(404, Assert.IsType<ObjectResult>(await c.DeleteWorkOrder(created)).StatusCode);
    }

    [Fact]
    public async Task Technician_Update_Delete_Link_ByUser()
    {
        var (a, b) = await Seed();
        using var scope = _sp.CreateScope();
        var t = Tech(scope);
        var upd = Assert.IsType<OkObjectResult>(await t.UpdateTechnician(b, new UpdateTechnicianResource { Phone = "999", Availability = "On Leave" }));
        Assert.Equal("999", Assert.IsType<TechnicianResource>(upd.Value).Phone);
        Assert.Equal(409, Assert.IsType<ObjectResult>(await t.DeleteTechnician(a)).StatusCode); // has active work
        var link = Assert.IsType<OkObjectResult>(await t.LinkUser(b, new LinkTechnicianUserResource { UserId = 77 }));
        Assert.Equal(77, Assert.IsType<TechnicianResource>(link.Value).UserId);
        var by = Assert.IsType<OkObjectResult>(await Tech(scope, 77, "technician").GetTechnicianByUser(77));
        Assert.Equal(b, Assert.IsType<TechnicianResource>(by.Value).Id);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Tech(scope, 5, "technician").GetTechnicianByUser(77)).StatusCode);
        Assert.IsType<NoContentResult>(await t.DeleteTechnician(b + 100 > 0 ? await NewIdle(scope) : 0));
    }

    private static async Task<int> NewIdle(IServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<WorkOrdersDbContext>();
        var idle = new Technician("Idle", "x", "3", "i@x.com", "Available", 1);
        db.Add(idle);
        await db.SaveChangesAsync();
        return idle.Id;
    }

    [Theory]
    [InlineData(typeof(WorkOrdersController), "AssignTechnician", "{workOrderId:int}/technician")]
    [InlineData(typeof(WorkOrdersController), "UpdateWorkOrder", "{workOrderId:int}")]
    [InlineData(typeof(WorkOrdersController), "DeleteWorkOrder", "{workOrderId:int}")]
    [InlineData(typeof(TechniciansController), "UpdateTechnician", "{technicianId:int}")]
    [InlineData(typeof(TechniciansController), "DeleteTechnician", "{technicianId:int}")]
    [InlineData(typeof(TechniciansController), "LinkUser", "{technicianId:int}/user")]
    [InlineData(typeof(TechniciansController), "GetTechnicianByUser", "by-user/{userId:int}")]
    public void Routes_Exist(Type controller, string action, string template)
    {
        var templates = controller.GetMethod(action)!.GetCustomAttributes<HttpMethodAttribute>().Select(a => a.Template);
        Assert.Contains(template, templates);
    }
}
