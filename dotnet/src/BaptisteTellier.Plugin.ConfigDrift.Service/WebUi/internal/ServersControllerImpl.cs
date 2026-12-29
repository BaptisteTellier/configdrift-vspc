using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using BaptisteTellier.Plugin.ConfigDrift.Vspc;
using Microsoft.EntityFrameworkCore;
using Veeam.VSPC.Plugin.SDK.Audit;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;
using Veeam.VSPC.Plugin.SDK.WebUi;
using Latest = BaptisteTellier.Plugin.ConfigDrift.WebUi.Api.v_latest.Models;

namespace BaptisteTellier.Plugin.ConfigDrift.WebUi.Api;

public sealed class ServersControllerImpl(
    IBackupServerDirectory directory, IDbContextFactory<DriftDbContext> databases, IPluginSettings<DriftSettings> settings, ScanQueue queue, IVspcAuditLog audit) : CVeeamControllerImplementationBase
{
    public async Task<VeeamActionResult<Latest.DriftServerList>> GetServers()
    {
        var (servers, _) = await directory.ListAsync(RequestAborted);
        var current = settings.Get(PluginOwners.Provider);
        await using var db = await databases.CreateDbContextAsync(RequestAborted);
        var latest = (await db.Scans.AsNoTracking().GroupBy(scan => scan.ServerUid).Select(group => group.OrderByDescending(scan => scan.StartedAt).First()).ToListAsync(RequestAborted))
            .ToDictionary(scan => scan.ServerUid);
        var first = await db.Scans.AsNoTracking().Where(scan => scan.State == ScanState.Completed).GroupBy(scan => scan.ServerUid)
            .Select(group => new { group.Key, At = group.Min(scan => scan.StartedAt) }).ToDictionaryAsync(group => group.Key, group => group.At, RequestAborted);

        return new Latest.DriftServerList(servers.Select(server =>
        {
            var scan = latest.GetValueOrDefault(server.Uid);
            var scanned = !current.ExcludedServers.Contains(server.Uid);
            return new Latest.DriftServer(
                uid: server.Uid, name: server.Name, companyUid: server.OrganizationUid, companyName: server.CompanyName, version: server.Version, scanned: scanned,
                lastScanAt: scan?.StartedAt.UtcDateTime, lastState: scan is null ? null : EnumMap.ToDto(scan.State), lastError: scan?.Error,
                lastNotes: scan?.Notes.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList() ?? [],
                firstScanAt: first.TryGetValue(server.Uid, out var at) ? at.UtcDateTime : null,
                nextScanAt: scanned && current.ScheduleEnabled && scan?.State == ScanState.Completed ? scan.StartedAt.AddHours(current.IntervalHours).UtcDateTime : null);
        }).ToList());
    }

    public async Task<VeeamActionResult<Latest.OperationResult>> SelectServers(Latest.ServerSelectionRequest body)
    {
        var (servers, _) = await directory.ListAsync(RequestAborted);
        var wanted = (body.ServerUids ?? []).ToHashSet();
        var selected = servers.Where(server => wanted.Contains(server.Uid)).ToList();
        if (selected.Count == 0)
            return NotFound("Veeam Service Provider Console does not manage the selected backup servers.");

        await settings.UpdateAsync(PluginOwners.Provider, changed =>
        {
            changed.ExcludedServers.RemoveAll(wanted.Contains);
            if (!body.Scanned)
                changed.ExcludedServers.AddRange(selected.Select(server => server.Uid));
        }, CancellationToken.None);
        await audit.RecordAsync(new VspcAuditEvent("servers.selected", $"{(body.Scanned ? "Included" : "Excluded")} {selected.Count} backup server(s) {(body.Scanned ? "in" : "from")} the configuration scans: {string.Join(", ", selected.Take(20).Select(server => server.Name))}{(selected.Count > 20 ? ", …" : "")}."));
        return new Latest.OperationResult(true, body.Scanned ? $"{selected.Count} server(s) will be scanned." : $"{selected.Count} server(s) will not be scanned.");
    }

    public async Task<VeeamActionResult<Latest.OperationResult>> ScanServers(Latest.ScanRequest body)
    {
        var (servers, _) = await directory.ListAsync(RequestAborted);
        var wanted = (body.ServerUids ?? []).ToHashSet();
        if (body.AllServers != true && wanted.Count == 0)
            return BadRequest("Select at least one backup server.");

        // A uid from the browser is a claim. Only a server that VSPC lists is ever called.
        var excluded = settings.Get(PluginOwners.Provider).ExcludedServers.ToHashSet();
        var selected = body.AllServers == true ? servers.Where(server => !excluded.Contains(server.Uid)).ToList() : servers.Where(server => wanted.Contains(server.Uid)).ToList();
        if (selected.Count == 0)
            return NotFound("There is no backup server to scan.");

        var started = await queue.AddAsync(selected, manual: true, CancellationToken.None);
        if (started > 0)
            await audit.RecordAsync(new VspcAuditEvent("scan.started", $"Started {started} configuration scan(s)."));
        return new Latest.OperationResult(true, started == 0 ? "A scan of the selected servers is already in progress." : $"Started {started} scan(s).");
    }
}
