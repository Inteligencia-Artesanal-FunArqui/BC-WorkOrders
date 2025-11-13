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
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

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

// JWT Configuration (optional, for secured endpoints)
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["Secret"];
if (!string.IsNullOrEmpty(secretKey))
{
    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidAudience = jwtSettings["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
            ClockSkew = TimeSpan.Zero
        };
    });
}

// Dependency Injection - Repositories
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

// Dependency Injection - ACL Facades
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Interfaces.ACL.IWorkOrderContextFacade,
    OsitoPolar.WorkOrders.Service.Application.ACL.WorkOrderContextFacade>();

// Dependency Injection - EventBus and Mediator
builder.Services.AddScoped<OsitoPolar.WorkOrders.Service.Shared.Domain.Services.IEventBus,
    OsitoPolar.WorkOrders.Service.Shared.Infrastructure.EventBus.CortexEventBus>();
builder.Services.AddScoped<Cortex.Mediator.IMediator, Cortex.Mediator.Mediator>();

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
});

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

    // JWT Authentication in Swagger (optional)
    if (!string.IsNullOrEmpty(secretKey))
    {
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            In = ParameterLocation.Header,
            Description = "Please enter JWT with Bearer prefix",
            Name = "Authorization",
            Type = SecuritySchemeType.ApiKey,
            Scheme = "Bearer"
        });
        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    }
});

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<WorkOrdersDbContext>();
    try
    {
        context.Database.CanConnect();
        Console.WriteLine("✅ Database connection successful");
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

app.UseCors("AllowAllPolicy");

if (!string.IsNullOrEmpty(secretKey))
{
    app.UseAuthentication();
}
app.UseAuthorization();

app.MapControllers();

Console.WriteLine("🚀 WorkOrders Service running on port 5004");

app.Run();
