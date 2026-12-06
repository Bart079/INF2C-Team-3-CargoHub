using Project.Middleware;
using Project.Migrations;
using Microsoft.OpenApi.Models;


var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsEnvironment("Testing"))
{
    AccountPermissionsMigration.Run();
    ApiKeyEndpointPermissionsMigration.Run();
    SwaggerAccountPermissionsMigration.Run();
}

builder.Services.AddControllers();

// Centrale exception handling
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();

builder.Services.Configure<ExceptionHandlerOptions>(options =>
    options.AllowStatusCode404Response = true);

// Swagger  
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Description = "Enter your API key.",
        Name = "X-API-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Services
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IApiKeyService, ApiKeyService>();
builder.Services.AddScoped<IClientService, ClientService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IItemGroupService, ItemGroupService>();
builder.Services.AddScoped<IItemLineService, ItemLineService>();
builder.Services.AddScoped<IItemTypeService, ItemTypeService>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<ILocationService, LocationService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IShipmentService, ShipmentService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<IWarehouseService, WarehouseService>();
// Performance logging service
builder.Services.AddSingleton<IPerformanceLogService>(provider =>
{
    // Haal de configuratie en omgeving op
    var configuration =
        provider.GetRequiredService<IConfiguration>();

    // Haal de logdirectory op uit de configuratie of gebruik een standaardwaarde
    var environment =
        provider.GetRequiredService<IWebHostEnvironment>();

    string directory =
        configuration["Performance:LogDirectory"]
        ?? "Logs/Performance";

    string path = Path.GetFullPath(
        directory,
        environment.ContentRootPath);

    return new PerformanceLogService(path);
});

builder.Services.AddSingleton<IAccessLogService>(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var environment = provider.GetRequiredService<IWebHostEnvironment>();
    string directory =
        configuration["AccessLog:LogDirectory"]
        ?? "Logs/Access";
    string path = Path.GetFullPath(directory, environment.ContentRootPath);

    return new AccessLogService(path);
});

var app = builder.Build();
// Performance logging middleware
app.UseMiddleware<PerformanceMiddleware>();

// Centrale exception handler
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<APIKeyMiddleware>(); // moet voor mapcontrollers eerst checken dan api endpoints beschikbaarmaken

app.MapControllers();

// Health endpoint
app.MapHealthChecks("/api/v2/health");

app.Run();

public partial class Program { }
