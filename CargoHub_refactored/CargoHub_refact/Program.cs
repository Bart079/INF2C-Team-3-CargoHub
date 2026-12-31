using Project.DataAccess;
using Project.Middleware;
using Project.Migrations;
using Microsoft.OpenApi.Models;
using Project.Logic.Configuration;
using Project.Logic.Interfaces;
using Project.Logic.Services;
using Microsoft.Extensions.Options;
using Project.Encryption;

DotNetEnv.Env.Load(); //env lezer bij dotnetrun

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsEnvironment("Testing"))
{
    AccountPermissionsMigration.Run();
    
    var floorManagerEmail = builder.Configuration["FloorManager:Email"];
    FloorManagerMigration.Run(floorManagerEmail);

    ApiKeyEndpointPermissionsMigration.Run();
    ApiKeyCreationPermissionsMigration.Run();
    SwaggerAccountPermissionsMigration.Run();
    RateLimitConfigurationMigration.Run();
    NotificationAndRowStatusMigration.Run();
    NotificationSettingsMigration.Run();
    builder.Services.AddHostedService<BlockageBackgroundService>();
    ApiKeyManagementMigration.Run();
}

builder.Services.AddControllers();

// Centrale exception handling
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();

// Resource protection
builder.Services.AddCargoHubRateLimiting(builder.Configuration);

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
builder.Services
    .AddOptions<ResendOptions>()
    .Bind(builder.Configuration.GetSection("Resend"))
    .Validate(
        options => !options.Enable ||
            !string.IsNullOrWhiteSpace(options.ApiKey),
            "Resend is enabled, but the API key is missing")
    .ValidateOnStart();

builder.Services.AddHttpClient<IEmailService, ResendEmailService>();
builder.Services.AddScoped<IBlockageService, BlockageService>();
builder.Services.AddScoped<NotificationQueueService>();
builder.Services.AddScoped<AccountAcces>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IRateLimitConfigurationManagementService, RateLimitConfigurationManagementService>();
builder.Services.AddScoped<IApiKeyService, ApiKeyService>();
builder.Services.AddScoped<IApiKeyManagementService, ApiKeyManagementService>();
builder.Services.AddScoped<IApiKeyProfileService, ApiKeyProfileService>();

builder.Services.AddSingleton<IEncryptionKeyProvider, EncryptionKeyProvider>();
builder.Services.AddSingleton<IEncryptionService, EncryptionService>();
// Gebruik de bestaande opslag tot sleutelbeheer (#255) en migratie (#151) klaar zijn.
//builder.Services.AddScoped(_ => ClientAcces.ForLegacyDatabase());
builder.Services.AddScoped<ClientAcces>();
builder.Services.AddScoped<IClientService, ClientService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IItemGroupService, ItemGroupService>();
builder.Services.AddScoped<IItemLineService, ItemLineService>();
builder.Services.AddScoped<IItemTypeService, ItemTypeService>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<ILocationService, LocationService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IShipmentService, ShipmentService>();
builder.Services.AddScoped<SupplierAcces>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<WarehouseAcces>();
builder.Services.AddScoped<IWarehouseService, WarehouseService>();
// Performance logging service
builder.Services.AddSingleton<PerformanceLogService>(provider =>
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
// Lezen en schrijven gebruiken dezelfde service en dezelfde lock.
builder.Services.AddSingleton<IPerformanceLogService>(provider =>
    provider.GetRequiredService<PerformanceLogService>());
builder.Services.AddSingleton<IPerformanceLogReader>(provider =>
    provider.GetRequiredService<PerformanceLogService>());
builder.Services.AddScoped<IPerformanceMetricsService, PerformanceMetricsService>();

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

builder.Services
    .AddOptions<PerformanceOptions>()
    .Bind(builder.Configuration.GetSection("Performance"))
    .Validate(
        options => double.IsFinite(options.ThresholdMs)
            && options.ThresholdMs > 0,
        "Performance threshold must be greater than zero.")
    .ValidateOnStart();

builder.Services
    .AddHttpClient("PerformanceNotifications", client =>
    {
        client.Timeout = TimeSpan.FromSeconds(10);
    })
    .RemoveAllLoggers();

builder.Services.AddSingleton<PerformanceNotificationService>();
builder.Services.AddSingleton<IPerformanceNotificationService>(
    provider => provider.GetRequiredService<PerformanceNotificationService>());
builder.Services.AddHostedService<PerformanceNotificationService>(
    provider => provider.GetRequiredService<PerformanceNotificationService>());

var app = builder.Build();
// Laad opgeslagen configuraties voor de eerste request. Bestaande tests gebruiken eigen databases.
if (!app.Environment.IsEnvironment("Testing"))
    await app.Services.GetRequiredService<RateLimitConfigurationService>().InitializeAsync();
// Performance logging middleware
app.UseMiddleware<PerformanceMiddleware>();

// Centrale exception handler
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<APIKeyMiddleware>(); // moet voor mapcontrollers eerst checken dan api endpoints beschikbaarmaken

// Rate limiting gebruikt de identiteit van de gevalideerde API-key.
app.UseRateLimiter();

app.MapControllers();

// Health endpoint
app.MapHealthChecks("/api/v2/health");

app.Run();

public partial class Program { }
