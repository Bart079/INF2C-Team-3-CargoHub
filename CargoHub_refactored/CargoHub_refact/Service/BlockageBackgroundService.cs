using Microsoft.Extensions.Options;
using Project.Logic.Configuration;
using Project.DataAccess;
namespace Project.Logic.Services;
using Microsoft.Extensions.Configuration;

public class BlockageBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeSpan _interval;

    public BlockageBackgroundService(IServiceScopeFactory scopeFactory, IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        var intervalMinutes = configuration.GetValue<int>("Blockage:CheckIntervalMinutes", 15);
        if (intervalMinutes <= 0)
        {
            throw new InvalidOperationException("Blockage CheckIntervalMinutes must be greater than zero.");
        };
        _interval = TimeSpan.FromMinutes(intervalMinutes);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var blockageService = scope.ServiceProvider.GetRequiredService<IBlockageService>();

                await blockageService.CheckBlockagesAsync();
                
                var resendOptions = scope.ServiceProvider.GetRequiredService<IOptions<ResendOptions>>().Value;

                if (resendOptions.Enable)
                {
                    var managerEmail = await NotificationSettingsAcces.GetSelectedManagerEmail();
                    if (!string.IsNullOrWhiteSpace(managerEmail))
                    {
                        var queueService = scope.ServiceProvider.GetRequiredService<NotificationQueueService>();

                        await queueService.ProcessQueueAsync(managerEmail);
                    }
                    else
                    {
                        Console.WriteLine("No notification manager has been selected.");
                    }
                }
            }
            catch (Exception ex)
            {
                // Tijdelijk loggen via de console
                Console.WriteLine($"BlockageBackgroundService error: {ex}");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }
}