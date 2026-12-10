using Microsoft.Extensions.Options;
using Project.DataAccess;

public sealed class RateLimitConfigurationService : IRateLimitConfigurationService
{
    private readonly RateLimitOptions _options;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private Snapshot _snapshot = new(new(), new());
    private long _revision;

    private readonly record struct Scope(int? UserId, string Method, string Route);
    private readonly record struct Limits(int PermitLimit, int WindowSeconds, int SegmentsPerWindow);
    private sealed record Snapshot(Dictionary<Scope, Limits> Configurations, Dictionary<Scope, long> Revisions);

    public RateLimitConfigurationService(IOptions<RateLimitOptions> options)
    {
        _options = options.Value;
    }

    public RateLimitOptions GetOptions(string method, string route) => GetActiveOptions(0, method, route).Options;

    public (RateLimitOptions Options, long Revision) GetActiveOptions(int userId, string method, string route)
    {
        var snapshot = Volatile.Read(ref _snapshot);
        var specific = new Scope(userId, method, route);
        var general = new Scope(null, method, route);
        bool hasSpecific = snapshot.Configurations.TryGetValue(specific, out var limits);
        if (!hasSpecific && !snapshot.Configurations.TryGetValue(general, out limits))
            limits = new Limits(_options.PermitLimit, _options.WindowSeconds, _options.SegmentsPerWindow);

        // Een gewijzigde of verwijderde configuratie krijgt een nieuwe limiter-partitie.
        var revision = snapshot.Revisions.GetValueOrDefault(specific);
        if (!hasSpecific)
            revision = Math.Max(revision, snapshot.Revisions.GetValueOrDefault(general));
        return (new RateLimitOptions { PermitLimit = limits.PermitLimit,
            WindowSeconds = limits.WindowSeconds, SegmentsPerWindow = limits.SegmentsPerWindow }, revision);
    }

    public async Task InitializeAsync()
    {
        await _writeLock.WaitAsync();
        try { await ReloadAsync(); }
        finally { _writeLock.Release(); }
    }

    // Serialiseer wijzigingen zodat een oudere snapshot geen nieuwere overschrijft.
    public async Task<T> ChangeAsync<T>(Func<Task<T>> change)
    {
        await _writeLock.WaitAsync();
        try
        {
            var result = await change();
            await ReloadAsync();
            return result;
        }
        finally { _writeLock.Release(); }
    }

    private async Task ReloadAsync()
    {
        var rows = await RateLimitConfigurationAcces.GetAll();
        var next = rows.ToDictionary(row => new Scope(row.UserId, row.Method, row.Route),
            row => new Limits(row.PermitLimit, row.WindowSeconds, row.SegmentsPerWindow));
        var previous = Volatile.Read(ref _snapshot);
        var revisions = new Dictionary<Scope, long>(previous.Revisions);
        foreach (var scope in previous.Configurations.Keys.Union(next.Keys))
        {
            bool had = previous.Configurations.TryGetValue(scope, out var oldLimits);
            bool has = next.TryGetValue(scope, out var newLimits);
            if (had != has || oldLimits != newLimits)
                revisions[scope] = ++_revision;
        }
        Volatile.Write(ref _snapshot, new Snapshot(next, revisions));
    }
}
