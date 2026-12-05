using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

public class PerformanceNotificationServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // Test of de notificatie via POST wordt verstuurd met de juiste gegevens.
    [Fact]
    public async Task Enqueue_SendsCorrectWebhookPayload()
    {
        var received = new TaskCompletionSource<(HttpMethod Method, Uri? Url, string Body)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new PerformanceWebhookTestHandler(async (request, token) =>
        {
            received.TrySetResult((request.Method, request.RequestUri,
                await request.Content!.ReadAsStringAsync(token)));
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var service = CreateService(handler);
        await service.StartAsync(CancellationToken.None);
        try
        {
            var entry = CreateEntry();
            service.Enqueue(entry);
            var result = await received.Task.WaitAsync(Timeout);

            Assert.Equal(HttpMethod.Post, result.Method);
            Assert.Equal(new Uri("https://example.invalid/webhook"), result.Url);
            using var json = JsonDocument.Parse(result.Body);
            string content = json.RootElement.GetProperty("content").GetString()!;
            Assert.Contains(entry.Endpoint, content);
            Assert.Contains($"Duration: {entry.DurationMs:F2} ms", content);
            Assert.Contains("Threshold: 300 ms", content);
            Assert.Contains(entry.Timestamp.ToString("O"), content);
            Assert.Equal(0, json.RootElement.GetProperty("allowed_mentions")
                .GetProperty("parse").GetArrayLength());
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    // Test of meerdere notificaties in dezelfde volgorde worden verwerkt.
    [Fact]
    public async Task Enqueue_MultipleEntries_AreSentInOrder()
    {
        var received = new List<string>();
        var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new PerformanceWebhookTestHandler(async (request, token) =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            received.Add(json.RootElement.GetProperty("content").GetString()!);
            if (received.Count == 3) completed.TrySetResult(true);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var service = CreateService(handler);
        await service.StartAsync(CancellationToken.None);
        try
        {
            for (int i = 1; i <= 3; i++) service.Enqueue(CreateEntry($"/api/v2/items/{i}"));
            await completed.Task.WaitAsync(Timeout);
            for (int i = 1; i <= 3; i++) Assert.Contains($"`/api/v2/items/{i}`", received[i - 1]);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    // Test of de volgende notificatie nog wordt verstuurd als Discord een foutstatus teruggeeft.
    // Test ook of de wachtrij blijft werken wanneer de verbinding zelf mislukt.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enqueue_FailedWebhook_ContinuesProcessing(bool connectionFails)
    {
        int calls = 0;
        var second = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new PerformanceWebhookTestHandler(async (request, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                if (connectionFails) throw new HttpRequestException("Webhook unreachable");
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }
            second.TrySetResult(await request.Content!.ReadAsStringAsync(token));
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        using var service = CreateService(handler);
        await service.StartAsync(CancellationToken.None);
        try
        {
            service.Enqueue(CreateEntry("/first"));
            service.Enqueue(CreateEntry("/second"));
            Assert.Contains("/second", await second.Task.WaitAsync(Timeout));
            Assert.Equal(2, calls);
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    // Test of het toevoegen van een notificatie niet wacht op een trage webhook.
    [Fact]
    public async Task Enqueue_SlowWebhook_DoesNotBlockQueueing()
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
        using var service = CreateService(handler);
        await service.StartAsync(CancellationToken.None);
        try
        {
            await Task.Run(() => service.Enqueue(CreateEntry())).WaitAsync(Timeout);
            await started.Task.WaitAsync(Timeout);
            await Task.Run(() => service.Enqueue(CreateEntry())).WaitAsync(Timeout);
            Assert.False(second.Task.IsCompleted);
            release.TrySetResult(true);
            await second.Task.WaitAsync(Timeout);
        }
        finally
        {
            release.TrySetResult(true);
            await service.StopAsync(CancellationToken.None);
        }
    }

    private static PerformanceNotificationService CreateService(HttpMessageHandler handler)
    {
        return new PerformanceNotificationService(
            new PerformanceWebhookTestClientFactory(handler),
            Options.Create(new PerformanceOptions { DiscordWebhookUrl = "https://example.invalid/webhook" }),
            NullLogger<PerformanceNotificationService>.Instance);
    }

    private static PerformanceLogEntry CreateEntry(string endpoint = "/api/v2/items") => new()
    {
        Endpoint = endpoint,
        DurationMs = 450.25,
        Timestamp = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero)
    };
}
