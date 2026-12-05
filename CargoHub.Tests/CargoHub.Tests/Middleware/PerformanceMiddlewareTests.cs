using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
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
            NullLogger<PerformanceMiddleware>.Instance);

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
            NullLogger<PerformanceMiddleware>.Instance);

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

    [Fact]
    public async Task InvokeAsync_LogsAccountAndRoleForRequest()
    {
        var context = CreateContext(out var responseFeature);
        context.Items[ApiRequestIdentity.AccountIdKey] = 42;
        context.Items[ApiRequestIdentity.RoleKey] = "admin";
        var accessLogService = new TestAccessLogService();
        var middleware = new PerformanceMiddleware(
            _ => Task.CompletedTask,
            new FakePerformanceLogService(),
            accessLogService,
            NullLogger<PerformanceMiddleware>.Instance);

        await middleware.InvokeAsync(context);
        await responseFeature.CompleteAsync();

        var entry = Assert.Single(accessLogService.Entries);
        Assert.Equal("/api/v2/items", entry.Endpoint);
        Assert.Equal(42, entry.Account);
        Assert.Equal("admin", entry.Role);
        Assert.NotEqual(default(DateTimeOffset), entry.Timestamp);
    }

    // Maakt een Nep enivironment voor de middleware met een neppe PerformanceLogService
    private static PerformanceMiddleware CreateMiddleware(
        IPerformanceLogService service)
    {
        return new PerformanceMiddleware(
            _ => Task.CompletedTask,
            service,
            new TestAccessLogService(),
            NullLogger<PerformanceMiddleware>.Instance);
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
        public List<AccessLogEntry> Entries { get; } = new();

        public Task LogAsync(AccessLogEntry entry)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AccessLogEntry>> GetAuditEntriesAsync(
            DateTimeOffset from,
            DateTimeOffset to) =>
            Task.FromResult<IReadOnlyList<AccessLogEntry>>(
                Array.Empty<AccessLogEntry>());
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