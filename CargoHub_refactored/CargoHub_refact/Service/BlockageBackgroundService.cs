using Microsoft.Extensions.Options;
using Project.Logic.Configuration;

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
                    
                    var smtpOptions = scope.ServiceProvider.GetRequiredService<IOptions<SmtpOptions>>().Value;
                    
                    if (smtpOptions.Enable)
                    {
                        var queueService = scope.ServiceProvider.GetRequiredService<NotificationQueueService>();
                        var recipient = smtpOptions.Username;
                        await queueService.ProcessQueueAsync(recipient);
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