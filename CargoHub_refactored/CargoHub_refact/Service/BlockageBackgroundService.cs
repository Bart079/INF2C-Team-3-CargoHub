using Microsoft.Extensions.Options;
using Project.Logic.Configuration;
using Project.DataAccess;
namespace Project.Logic.Services;

public class BlockageBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeSpan _interval;

    public BlockageBackgroundService(
        IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
        _interval = TimeSpan.FromMinutes(15);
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
                    var managers = await AccountAcces.GetByRole("manager");
                    var manager = managers.FirstOrDefault();

                    if (manager != null && !string.IsNullOrWhiteSpace(manager.Email))
                    {
                        var queueService = scope.ServiceProvider.GetRequiredService<NotificationQueueService>();
                        await queueService.ProcessQueueAsync(manager.Email);
                    }
                    else
                    {
                        Console.WriteLine("No floor manager account found");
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