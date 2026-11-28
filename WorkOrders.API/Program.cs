using OsitoPolar.Shared.Caching;
using OsitoPolar.Shared.Resilience;
using OsitoPolar.Shared.Health;
using Microsoft.EntityFrameworkCore;
using MySql.EntityFrameworkCore.Extensions;
using Microsoft.OpenApi.Models;
using OsitoPolar.WorkOrders.Service.Domain.Repositories;
using OsitoPolar.WorkOrders.Service.Domain.Services;
using OsitoPolar.WorkOrders.Service.Application.Internal.CommandServices;
using OsitoPolar.WorkOrders.Service.Application.Internal.QueryServices;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.WorkOrders.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Tokens.JWT.Configuration;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Tokens.JWT.Services;
using OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Pipeline.Middleware.Extensions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("Retry-After"));
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings__DefaultConnection is not configured (set it via environment).");

builder.Services.AddDbContext<WorkOrdersDbContext>(options =>
{
    if (connectionString != null)
    {
        options.UseMySQL(connectionString)
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
    }
});

// CRÍTICO: Register DbContext as base class for UnitOfWork and BaseRepository
// Sin esto, obtendrás error: "Unable to resolve service for type 'Microsoft.EntityFrameworkCore.DbContext'"
builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<WorkOrdersDbContext>());

// JWT Token Configuration - Must use same secret as IAM Service
builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("TokenSettings"));
if (string.IsNullOrWhiteSpace(builder.Configuration["TokenSettings:Secret"]))
    throw new InvalidOperationException("TokenSettings__Secret is not configured (set it via environment).");
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddTransient<ServiceTokenHandler>();

// Dependency Injection - Repositories
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox.IInbox, OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Inbox.EfInbox>();
builder.Services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
builder.Services.AddScoped<ITechnicianRepository, TechnicianRepository>();

// Dependency Injection - Unit of Work
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Shared.Domain.Repositories.IUnitOfWork,
    OsitoPolar.WorkOrders.Service.Shared.Infrastructure.Persistence.EFC.Repositories.UnitOfWork>();

// Dependency Injection - Services
builder.Services.AddScoped<IWorkOrderCommandService, WorkOrderCommandService>();
builder.Services.AddScoped<IWorkOrderQueryService, WorkOrderQueryService>();
builder.Services.AddScoped<ITechnicianCommandService, TechnicianCommandService>();
builder.Services.AddScoped<ITechnicianQueryService, TechnicianQueryService>();
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Application.Internal.Portal.TechnicianPortalService>();

// Dependency Injection - ACL Facades (outbound - for other services to call WorkOrders)
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Interfaces.ACL.IWorkOrderContextFacade,
    OsitoPolar.WorkOrders.Service.Application.ACL.WorkOrderContextFacade>();

// ✅ PHASE 2: HTTP Facades for Microservices Communication
// Register HTTP clients with base addresses from configuration
builder.Services.AddHttpClient<OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL.IEquipmentContextFacade,
    OsitoPolar.WorkOrders.Service.Application.ACL.Services.EquipmentHttpFacade>(client =>
{
    var equipmentUrl = builder.Configuration["ServiceUrls:EquipmentService"]
        ?? throw new InvalidOperationException("EquipmentService URL not configured");
    client.BaseAddress = new Uri(equipmentUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "WorkOrders-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

builder.Services.AddHttpClient<OsitoPolar.WorkOrders.Service.Shared.Interfaces.ACL.INotificationsContextFacade,
    OsitoPolar.WorkOrders.Service.Application.ACL.Services.NotificationsHttpFacade>(client =>
{
    var notificationsUrl = builder.Configuration["ServiceUrls:NotificationsService"]
        ?? throw new InvalidOperationException("NotificationsService URL not configured");
    client.BaseAddress = new Uri(notificationsUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "WorkOrders-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// Dependency Injection - EventBus and Mediator
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Shared.Domain.Services.IEventBus,
    OsitoPolar.WorkOrders.Service.Shared.Infrastructure.EventBus.CortexEventBus>();
builder.Services.AddScoped<Cortex.Mediator.IMediator, Cortex.Mediator.Mediator>();

// ===========================
// MassTransit + RabbitMQ Configuration
// ===========================
builder.Services.AddMassTransit(x =>
{
    // One queue per service+consumer ("workorders-<Message>"): the default name is the consumer class name, so two services with a same-named consumer would compete for one queue and split the messages.
    x.SetEndpointNameFormatter(new DefaultEndpointNameFormatter("workorders-", includeNamespace: false));

    // Register Event Consumers
    x.AddConsumer<OsitoPolar.WorkOrders.Service.Application.EventHandlers.ServiceRequestAcceptedEventConsumer>();
    x.AddConsumer<OsitoPolar.WorkOrders.Service.Application.EventHandlers.TechnicianAssignedToServiceRequestEventConsumer>();

    // Configure RabbitMQ
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
        var rabbitMqPort = builder.Configuration["RabbitMQ:Port"] ?? "5672";
        var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
        var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] is { Length: > 0 } rmqPass ? rmqPass : "guest";

        cfg.Host($"rabbitmq://{rabbitMqHost}:{rabbitMqPort}", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPass);
        });

        // Configure message retry policy
        cfg.UseMessageRetry(r => r.Incremental(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)));

        // Auto-configure all consumers
        cfg.ConfigureEndpoints(context);
    });
});

Console.WriteLine("✅ MassTransit + RabbitMQ configured for WorkOrders Service");

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
})
    .AddJsonOptions(o => OsitoPolar.WorkOrders.Service.Shared.Contracts.ApiJson.Configure(o.JsonSerializerOptions));
OsitoPolar.WorkOrders.Service.Shared.Contracts.ApiContractExtensions.AddApiContract(builder.Services);

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OsitoPolar WorkOrders Service API",
        Version = "v1",
        Description = "WorkOrders Microservice - Manage work orders and technicians"
    });
    options.EnableAnnotations();
});

builder.Services.AddOsitoHealth().AddDbContextReadyCheck<WorkOrdersDbContext>();

builder.Services.AddLookupCache();

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<WorkOrdersDbContext>();
    try
    {
        if (builder.Configuration.GetValue<bool>("Database:UseMigrations")) context.Database.Migrate(); // baseline first, see SCHEMA-CHANGES.md
        else
        {
            context.Database.EnsureCreated();
            // Databases created by an older model never get new tables/columns from EnsureCreated: add them (additive, idempotent, never throws).
            if (builder.Configuration.GetValue("Database:AutoUpgrade", true))
                OsitoPolar.Shared.Schema.SchemaUpgrader.UpgradeAsync(context, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaUpgrader")).GetAwaiter().GetResult();
        }
        Console.WriteLine("✅ Database connection successful and schema ensured");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Database connection failed: {ex.Message}");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

OsitoPolar.WorkOrders.Service.Shared.Contracts.ApiContractExtensions.UseApiExceptionHandler(app);
app.UseCors("AllowAllPolicy");

// JWT Authorization Middleware - validates tokens and sets HttpContext.Items["User"]
app.UseRequestAuthorization();

app.UseAuthorization();

app.MapControllers();
app.MapOsitoHealth();

Console.WriteLine("🚀 WorkOrders Service running on port 5004");

app.Run();
