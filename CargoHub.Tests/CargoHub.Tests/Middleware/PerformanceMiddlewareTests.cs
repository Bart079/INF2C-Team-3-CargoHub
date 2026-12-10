using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Project.Middleware;

public class PerformanceMiddlewareTests
{
    // Test of de volgende middleware correct wordt aangeroepen
    [Fact]
    public async Task InvokeAsync_CallsNextMiddleware()
    {
        bool nextCalled = false;

        var context = new DefaultHttpContext();
        var service = new FakePerformanceLogService();

        var middleware = new PerformanceMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            service,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance,
            new FakePerformanceNotificationService(),
            Options.Create(new PerformanceOptions()));

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    // Test of de juiste endpoint wordt gelogd
    [Fact]
    public async Task InvokeAsync_LogsCorrectEndpoint()
    {
        var context = CreateContext(out var responseFeature);
        var service = new FakePerformanceLogService();

        var middleware = CreateMiddleware(service);

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        var entry = Assert.Single(service.Entries);

        Assert.Equal("/api/v2/items", entry.Endpoint);
    }

    // Test of de tijd van het request correct wordt gemeten
    [Fact]
    public async Task InvokeAsync_MeasuresRequestDuration()
    {
        var context = CreateContext(out var responseFeature);
        var service = new FakePerformanceLogService();

        var middleware = new PerformanceMiddleware(
            async _ => await Task.Delay(50),
            service,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance,
            new FakePerformanceNotificationService(),
            Options.Create(new PerformanceOptions()));

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        var entry = Assert.Single(service.Entries);

        Assert.True(entry.DurationMs >= 40);
    }

    // Test of de timestamp correct wordt opgeslagen in UTC
    [Fact]
    public async Task InvokeAsync_StoresValidTimestamp()
    {
        var context = CreateContext(out var responseFeature);
        var service = new FakePerformanceLogService();

        var middleware = CreateMiddleware(service);

        var before = DateTimeOffset.UtcNow;

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        var after = DateTimeOffset.UtcNow;

        var entry = Assert.Single(service.Entries);

        Assert.InRange(entry.Timestamp, before, after);
        Assert.Equal(TimeSpan.Zero, entry.Timestamp.Offset);
    }

    // Test of de logging pas plaatsvindt nadat de response is voltooid
    [Fact]
    public async Task InvokeAsync_OnlyLogsAfterResponseCompleted()
    {
        var context = CreateContext(out var responseFeature);
        var service = new FakePerformanceLogService();

        var middleware = CreateMiddleware(service);

        await middleware.InvokeAsync(context);

        Assert.Empty(service.Entries);

        await responseFeature.CompleteAsync();

        Assert.Single(service.Entries);
    }

    // Test of een fout tijdens het loggen correct wordt afgehandeld zonder dat de middleware crasht
    [Fact]
    public async Task InvokeAsync_LoggingFailure_DoesNotThrow()
    {
        var context = CreateContext(out var responseFeature);

        var service = new FakePerformanceLogService
        {
            ThrowException = true
        };

        var middleware = CreateMiddleware(service);

        await middleware.InvokeAsync(context);

        var exception = await Record.ExceptionAsync(
            () => responseFeature.CompleteAsync());

        Assert.Null(exception);
    }

    // Test of een request boven de ingestelde grenswaarde een notificatie oplevert.
    [Fact]
    public async Task InvokeAsync_AboveThreshold_EnqueuesNotification()
    {
        var context = CreateContext(out var responseFeature);
        var logs = new FakePerformanceLogService();
        var notifications = new FakePerformanceNotificationService();
        var middleware = new PerformanceMiddleware(
            async _ => await Task.Delay(30), logs,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance, notifications,
            Options.Create(new PerformanceOptions { ThresholdMs = 1 }));

        await middleware.InvokeAsync(context);
        Assert.Empty(notifications.Entries);
        await responseFeature.CompleteAsync();

        Assert.Same(Assert.Single(logs.Entries), Assert.Single(notifications.Entries));
    }

    // Test of een request onder de grenswaarde wel wordt gelogd maar geen notificatie geeft.
    [Fact]
    public async Task InvokeAsync_BelowThreshold_DoesNotEnqueueNotification()
    {
        var context = CreateContext(out var responseFeature);
        var logs = new FakePerformanceLogService();
        var notifications = new FakePerformanceNotificationService();
        var middleware = new PerformanceMiddleware(
            _ => Task.CompletedTask, logs,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance, notifications,
            Options.Create(new PerformanceOptions { ThresholdMs = double.MaxValue }));

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        Assert.Single(logs.Entries);
        Assert.Empty(notifications.Entries);
    }

    // Test of een trage request ook een notificatie oplevert als het loggen mislukt.
    [Fact]
    public async Task InvokeAsync_LoggingFails_StillEnqueuesNotification()
    {
        var context = CreateContext(out var responseFeature);
        var logs = new FakePerformanceLogService { ThrowException = true };
        var notifications = new FakePerformanceNotificationService();
        var middleware = new PerformanceMiddleware(
            async _ => await Task.Delay(30), logs,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance, notifications,
            Options.Create(new PerformanceOptions { ThresholdMs = 1 }));

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        Assert.Single(notifications.Entries);
    }

    // Maakt een Nep enivironment voor de middleware met een neppe PerformanceLogService
    private static PerformanceMiddleware CreateMiddleware(
        IPerformanceLogService service)
    {
        return new PerformanceMiddleware(
            _ => Task.CompletedTask,
            service,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance,
            new FakePerformanceNotificationService(),
            Options.Create(new PerformanceOptions()));
    }

    private static DefaultHttpContext CreateContext(
        out TestResponseFeature responseFeature)
    {
        var context = new DefaultHttpContext();

        responseFeature = new TestResponseFeature();

        context.Features.Set<IHttpResponseFeature>(
            responseFeature);

        context.Request.Path = "/api/v2/items";

        return context;
    }

    private sealed class FakePerformanceNotificationService
        : IPerformanceNotificationService
    {
        public List<PerformanceLogEntry> Entries { get; } = new();

        public void Enqueue(PerformanceLogEntry entry) => Entries.Add(entry);
    }

    private sealed class FakePerformanceLogService
        : IPerformanceLogService
    {
        public List<PerformanceLogEntry> Entries { get; }
            = new();

        public bool ThrowException { get; set; }

        public Task LogAsync(PerformanceLogEntry entry)
        {
            if (ThrowException)
            {
                throw new IOException("Logging failed");
            }

            Entries.Add(entry);

            return Task.CompletedTask;
        }
    }

    private sealed class TestAccessLogService : IAccessLogService
    {
        public List<AccessLogEntryModel> Entries { get; } = new();

        public Task LogAsync(AccessLogEntryModel entry)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AccessLogEntryModel>> GetAuditEntriesAsync(
            DateTimeOffset from,
            DateTimeOffset to) =>
            Task.FromResult<IReadOnlyList<AccessLogEntryModel>>(
                Array.Empty<AccessLogEntryModel>());
    }

    private sealed class TestResponseFeature
        : HttpResponseFeature
    {
        private readonly Stack<(
            Func<object, Task> Callback,
            object State)> _callbacks = new();

        public override void OnCompleted(
            Func<object, Task> callback,
            object state)
        {
            _callbacks.Push((callback, state));
        }

        public async Task CompleteAsync()
        {
            while (_callbacks.Count > 0)
            {
                var callback = _callbacks.Pop();

                await callback.Callback(callback.State);
            }
        }
    }
}