using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

public class PerformanceNotificationApiTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    // Test of de API de ingestelde grenswaarde uit de configuratie gebruikt.
    [Fact]
    public void ConfiguredThreshold_IsLoadedByApplication()
    {
        using var handler = new PerformanceWebhookTestHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        using var factory = CreateFactory("125", handler);
        using var client = factory.CreateClient();

        var options = factory.Services.GetRequiredService<IOptions<PerformanceOptions>>();
        Assert.Equal(125d, options.Value.ThresholdMs);
    }

    // Test of de applicatie niet opstart met een ongeldige grenswaarde.
    [Theory]
    [InlineData("0")]
    [InlineData("-100")]
    public void InvalidThreshold_PreventsApplicationStartup(string threshold)
    {
        using var handler = new PerformanceWebhookTestHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        using var factory = CreateFactory(threshold, handler);

        var exception = Record.Exception(() =>
        {
            using var client = factory.CreateClient();
        });

        Assert.NotNull(exception);
        Assert.Contains("Performance threshold must be greater than zero", exception.ToString());
    }

    // Test of een echte HTTP-request een notificatie veroorzaakt als de grenswaarde wordt overschreden.
    [Fact]
    public async Task HealthRequest_AboveThreshold_SendsNotification()
    {
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new PerformanceWebhookTestHandler(async (request, token) =>
        {
            received.TrySetResult(await request.Content!.ReadAsStringAsync(token));
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var factory = CreateFactory("0.000001", handler);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v2/health").WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v2/health", await received.Task.WaitAsync(Timeout));
    }

    // Test of de API gewoon responses teruggeeft terwijl Discord nog bezig is met een notificatie.
    [Fact]
    public async Task SlowWebhook_DoesNotBlockHttpRequests()
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var handler = new PerformanceWebhookTestHandler(async (_, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.TrySetResult(true);
                await release.Task.WaitAsync(token);
            }
            else second.TrySetResult(true);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var factory = CreateFactory("0.000001", handler);
        using var client = factory.CreateClient();
        try
        {
            using var firstResponse = await client.GetAsync("/api/v2/health").WaitAsync(Timeout);
            await started.Task.WaitAsync(Timeout);
            Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
            Assert.False(release.Task.IsCompleted);

            using var secondResponse = await client.GetAsync("/api/v2/health").WaitAsync(Timeout);
            Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
            Assert.Equal("Healthy", await secondResponse.Content.ReadAsStringAsync());
            Assert.False(second.Task.IsCompleted);

            release.TrySetResult(true);
            await second.Task.WaitAsync(Timeout);
        }
        finally
        {
            release.TrySetResult(true);
        }
    }

    // Test of een mislukte webhook de API niet laat crashen en een volgende notificatie nog werkt.
    [Fact]
    public async Task FailedWebhook_DoesNotBreakHttpRequests()
    {
        var firstAttempt = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondAttempt = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var handler = new PerformanceWebhookTestHandler((_, _) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                firstAttempt.TrySetResult(true);
                throw new HttpRequestException("Webhook unreachable");
            }
            secondAttempt.TrySetResult(true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        });
        using var factory = CreateFactory("0.000001", handler);
        using var client = factory.CreateClient();

        using var first = await client.GetAsync("/api/v2/health").WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await firstAttempt.Task.WaitAsync(Timeout);

        using var second = await client.GetAsync("/api/v2/health").WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await secondAttempt.Task.WaitAsync(Timeout);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        string threshold, HttpMessageHandler handler)
    {
        return new NotificationTestFactory(threshold, handler);
    }

    private sealed class NotificationTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _threshold;
        private readonly HttpMessageHandler _handler;

        public NotificationTestFactory(string threshold, HttpMessageHandler handler)
        {
            _threshold = threshold;
            _handler = handler;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Performance:ThresholdMs"] = _threshold,
                    ["Performance:DiscordWebhookUrl"] = "https://example.invalid/webhook"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHttpClientFactory>();
                services.AddSingleton<IHttpClientFactory>(new PerformanceWebhookTestClientFactory(_handler));
                // De bestandlogging is al getest bij NFR-2.1; hier testen we de notificaties.
                services.RemoveAll<IPerformanceLogService>();
                services.AddSingleton<IPerformanceLogService>(new NoOpLogService());
            });
        }
    }

    private sealed class NoOpLogService : IPerformanceLogService
    {
        public Task LogAsync(PerformanceLogEntry entry) => Task.CompletedTask;
    }
}
