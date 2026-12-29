using System.Collections.Concurrent;
using System.Threading.Channels;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using BaptisteTellier.Plugin.ConfigDrift.Vspc;
using Microsoft.EntityFrameworkCore;
using Veeam.VSPC.Plugin.SDK.Scheduling;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

/// <summary>The scans that wait, whoever asked for them. A server is in it once.</summary>
public sealed class ScanQueue(IDbContextFactory<DriftDbContext> databases, TimeProvider clock)
{
    private readonly Channel<(Guid ScanId, ManagedBackupServer Server)> _scans = Channel.CreateUnbounded<(Guid, ManagedBackupServer)>();
    private readonly ConcurrentDictionary<Guid, bool> _open = new();

    /// <summary>How many scans were added. A server that is waiting or being scanned is not added again.</summary>
    public async Task<int> AddAsync(IEnumerable<ManagedBackupServer> servers, bool manual, CancellationToken ct)
    {
        var added = servers.Where(server => _open.TryAdd(server.Uid, true)).Select(server => (Id: Guid.NewGuid(), Server: server)).ToList();
        if (added.Count == 0)
            return 0;

        try
        {
            await using var db = await databases.CreateDbContextAsync(ct);
            db.Scans.AddRange(added.Select(scan => new ScanRecord { Id = scan.Id, ServerUid = scan.Server.Uid, Manual = manual, StartedAt = clock.GetUtcNow(), State = ScanState.Queued }));
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            added.ForEach(scan => _open.TryRemove(scan.Server.Uid, out _));
            throw;
        }

        added.ForEach(scan => _scans.Writer.TryWrite(scan));
        return added.Count;
    }

    public bool IsOpen(Guid serverUid) => _open.ContainsKey(serverUid);

    public void Done(Guid serverUid) => _open.TryRemove(serverUid, out _);

    public IAsyncEnumerable<(Guid ScanId, ManagedBackupServer Server)> ReadAllAsync(CancellationToken ct) => _scans.Reader.ReadAllAsync(ct);
}

/// <summary>Carries out the scans, a few servers at once.</summary>
public sealed class ScanWorker(ScanQueue queue, Scanner scanner, IDbContextFactory<DriftDbContext> databases, TimeProvider clock, ILogger<ScanWorker> logger) : BackgroundService
{
    private const int MaxParallel = 4;

    /// <summary>In the start, not in the loop: no new scan can exist yet, so it cannot fail one of this process.</summary>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await databases.CreateDbContextAsync(cancellationToken);
            await db.Scans.Where(scan => scan.State == ScanState.Queued || scan.State == ScanState.Running).ExecuteUpdateAsync(
                update => update.SetProperty(scan => scan.State, ScanState.Failed).SetProperty(scan => scan.FinishedAt, clock.GetUtcNow()).SetProperty(scan => scan.Error, "The service stopped during the scan."),
                cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The store is not usable. /ready says so; the service must not exit.
            logger.LogError(exception, "The interrupted scans could not be closed.");
        }

        await base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(Enumerable.Range(0, MaxParallel).Select(_ => WorkAsync(stoppingToken)));

    private async Task WorkAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var (scanId, server) in queue.ReadAllAsync(ct))
            {
                try
                {
                    await scanner.ScanAsync(scanId, server, ct);
                }
                catch (Exception exception) when (!ct.IsCancellationRequested)
                {
                    logger.LogError(exception, "The scan {ScanId} could not be recorded.", scanId);
                    await FailAsync(scanId, ct);
                }
                finally
                {
                    queue.Done(server.Uid);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The service stops.
        }
    }

    private async Task FailAsync(Guid scanId, CancellationToken ct)
    {
        try
        {
            await using var db = await databases.CreateDbContextAsync(ct);
            await db.Scans.Where(scan => scan.Id == scanId).ExecuteUpdateAsync(
                update => update.SetProperty(scan => scan.State, ScanState.Failed).SetProperty(scan => scan.FinishedAt, clock.GetUtcNow())
                    .SetProperty(scan => scan.Error, "The scan failed because of an internal error. The plugin log has the details."), ct);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            logger.LogError(exception, "The scan {ScanId} could not be closed.", scanId);
        }
    }
}

/// <summary>Looks every few minutes which servers are due. The scans in the store say so, so a restart neither repeats nor loses one.</summary>
public sealed class ScheduledScanJob(
    IBackupServerDirectory directory, ScanQueue queue, IDbContextFactory<DriftDbContext> databases, IPluginSettings<DriftSettings> settings, TimeProvider clock) : IPluginJob
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(30);

    public async Task RunAsync(CancellationToken ct)
    {
        var current = settings.Get(PluginOwners.Provider);
        await using var db = await databases.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow();

        if (current.ScheduleEnabled)
        {
            var (servers, _) = await directory.ListAsync(ct);
            var latest = (await db.Scans.AsNoTracking().GroupBy(scan => scan.ServerUid).Select(group => group.OrderByDescending(scan => scan.StartedAt).First()).ToListAsync(ct))
                .ToDictionary(scan => scan.ServerUid);
            var excluded = current.ExcludedServers.ToHashSet();
            await queue.AddAsync(servers.Where(server => !excluded.Contains(server.Uid) && IsDue(latest.GetValueOrDefault(server.Uid), current.IntervalHours, now)), manual: false, ct);
        }

        var cutoff = now.AddDays(-current.KeepDays);
        await db.Changes.Where(change => change.OccurredAt < cutoff).ExecuteDeleteAsync(ct);
        await db.Versions.Where(version => version.ValidTo < cutoff).ExecuteDeleteAsync(ct);
        await db.Scans.Where(scan => scan.StartedAt < cutoff).ExecuteDeleteAsync(ct);
    }

    public static bool IsDue(ScanRecord? latest, int intervalHours, DateTimeOffset now)
    {
        if (latest is null)
            return true;
        var interval = TimeSpan.FromHours(intervalHours);
        // The job runs every five minutes: a minute of tolerance keeps the times from drifting through the day.
        return latest.State switch
        {
            ScanState.Queued or ScanState.Running => false,
            ScanState.Failed => now - latest.StartedAt >= (RetryAfterFailure < interval ? RetryAfterFailure : interval) - TimeSpan.FromMinutes(1),
            _ => now - latest.StartedAt >= interval - TimeSpan.FromMinutes(1),
        };
    }
}
