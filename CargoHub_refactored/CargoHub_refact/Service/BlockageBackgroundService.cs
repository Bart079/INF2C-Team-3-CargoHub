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

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var blockageService =
                    scope.ServiceProvider.GetRequiredService<IBlockageService>();

                var queueService =
                    scope.ServiceProvider.GetRequiredService<NotificationQueueService>();

                await blockageService.CheckBlockagesAsync();

                var configuration =
                    scope.ServiceProvider.GetRequiredService<IConfiguration>();

                var recipient = configuration["Smtp:Username"];

                if (!string.IsNullOrWhiteSpace(recipient))
                {
                    await queueService.ProcessQueueAsync(recipient);
                }
            }
            catch (Exception ex)
            {
                // Tijdelijk loggen via de console
                Console.WriteLine($"BlockageBackgroundService error: {ex.Message}");
            }

            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
        }
    }
}