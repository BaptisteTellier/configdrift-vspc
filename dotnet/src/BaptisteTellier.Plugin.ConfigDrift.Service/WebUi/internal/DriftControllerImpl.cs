using System.Globalization;
using BaptisteTellier.Plugin.ConfigDrift.Alarms;
using BaptisteTellier.Plugin.ConfigDrift.Reports;
using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using BaptisteTellier.Plugin.ConfigDrift.Vspc;
using Microsoft.EntityFrameworkCore;
using Veeam.VSPC.Plugin.SDK.Audit;
using Veeam.VSPC.Plugin.SDK.Auth;
using Veeam.VSPC.Plugin.SDK.Query;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;
using Veeam.VSPC.Plugin.SDK.WebUi;
using Latest = BaptisteTellier.Plugin.ConfigDrift.WebUi.Api.v_latest.Models;

namespace BaptisteTellier.Plugin.ConfigDrift.WebUi.Api;

/// <summary>The dashboard, the changes and the comparison. The policy of the host admits Portal Administrators only, who may see every server.</summary>
public sealed class DriftControllerImpl(
    IDbContextFactory<DriftDbContext> databases, DriftQueries queries, IBackupServerDirectory directory, IPluginSettings<DriftSettings> settings, DriftAlarmPublisher alarms,
    IVspcAuditLog audit, IVspcUserContextAccessor users, TimeProvider clock) : CVeeamControllerImplementationBase
{
    private const int MaxDays = 31;
    private const int MaxFields = 200;
    private const int MaxReview = 1000;
    private const int MaxExport = 10_000;

    /// <summary>What the header names. It has the numbers of all.</summary>
    private const int MaxAttention = 6;
    private const int MaxGaps = 3;

    public async Task<VeeamActionResult<Latest.Dashboard>> GetDashboard(Latest.DashboardRequest body)
    {
        if (body.Days is < 1 or > MaxDays)
            return BadRequest($"The dashboard shows between 1 and {MaxDays} days.");
        var last = DriftQueries.ParseDay(body.LastDay) ?? queries.Today;
        var days = Enumerable.Range(0, body.Days).Select(back => last.AddDays(back - body.Days + 1)).ToList();
        var query = new ChangeQuery
        {
            CompanyUid = body.CompanyUid,
            ServerUid = body.ServerUid,
            Categories = (body.Categories ?? []).Select(EnumMap.ToDomain).ToList(),
            OnlyRisky = body.OnlyRisky == true,
            OnlyUnreviewed = body.OnlyUnreviewed == true,
            FromDay = days[0],
            ToDay = last,
        };

        var (listed, _) = await directory.ListAsync(RequestAborted);
        var excluded = settings.Get(PluginOwners.Provider).ExcludedServers.ToHashSet();
        await using var db = await databases.CreateDbContextAsync(RequestAborted);
        var changes = await queries.Filter(db, query)
            .Select(change => new { change.ServerUid, change.OccurredAt, change.Category, change.Risky, Open = change.ReviewedAt == null && change.Category != ChangeCategory.Restore })
            .ToListAsync(RequestAborted);
        var byServer = changes.ToLookup(change => change.ServerUid);

        // A server that is no longer managed or scanned has no line, and its changes stay in the list of the changes.
        var servers = listed
            .Where(server => !excluded.Contains(server.Uid) && (body.CompanyUid is null || server.OrganizationUid == body.CompanyUid) && (body.ServerUid is null || server.Uid == body.ServerUid))
            .Where(server => body.OnlyWithChanges != true || byServer.Contains(server.Uid))
            // Who has something risky to look at comes first.
            .OrderByDescending(server => byServer[server.Uid].Count(change => change.Risky && change.Open)).ThenByDescending(server => byServer[server.Uid].Count(change => change.Open))
            .ThenBy(server => server.CompanyName, StringComparer.OrdinalIgnoreCase).ThenBy(server => server.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var paging = PluginGridPage.ToQuery(body.Offset, body.Limit);
        var page = servers.Skip(paging.EffectiveOffset).Take(paging.EffectiveLimit).ToList();
        var visible = servers.ToDictionary(server => server.Uid);
        var counted = changes.Where(change => visible.ContainsKey(change.ServerUid)).Select(change => new { change.ServerUid, Day = queries.DayOf(change.OccurredAt), change.Category, change.Risky, change.Open }).ToList();
        var cells = counted.ToLookup(change => (change.ServerUid, change.Day));

        // Counted in the store, one day at a time: a day has no name there, and a month of scans of all servers is a lot of rows.
        var scans = new Dictionary<(Guid Server, DateOnly Day), (int Done, int Failed)>();
        foreach (var day in days)
        {
            var (start, end) = (queries.StartOf(day), queries.StartOf(day.AddDays(1)));
            var ofDay = await db.Scans.AsNoTracking().Where(scan => scan.StartedAt >= start && scan.StartedAt < end)
                .GroupBy(scan => scan.ServerUid)
                .Select(group => new { group.Key, Done = group.Sum(scan => scan.State == ScanState.Completed ? 1 : 0), Failed = group.Sum(scan => scan.State == ScanState.Failed ? 1 : 0) })
                .ToListAsync(RequestAborted);
            foreach (var row in ofDay.Where(row => row.Done + row.Failed > 0))
                scans[(row.Key, day)] = (row.Done, row.Failed);
        }

        var gaps = await GapsAsync(db, servers, days, scans);
        var attention = counted.Where(change => change.Risky && change.Open).GroupBy(change => (change.ServerUid, change.Day)).OrderByDescending(group => group.Key.Day).ThenBy(group => visible[group.Key.ServerUid].Name, StringComparer.OrdinalIgnoreCase).ToList();
        return new Latest.Dashboard(
            days: days.Select(Text).ToList(),
            today: Text(queries.Today),
            rows: page.Select(server => new Latest.DashboardRow(
                serverUid: server.Uid,
                serverName: server.Name,
                companyName: server.CompanyName,
                cells: days.Select(day =>
                {
                    var own = cells[(server.Uid, day)].ToList();
                    var done = scans.GetValueOrDefault((server.Uid, day));
                    return new Latest.DashboardCell(
                        day: Text(day),
                        jobs: own.Count(change => change.Category == ChangeCategory.Job && !change.Risky),
                        servers: own.Count(change => change.Category == ChangeCategory.Server && !change.Risky),
                        restores: own.Count(change => change.Category == ChangeCategory.Restore),
                        risky: own.Count(change => change.Risky),
                        unreviewed: own.Count(change => change.Open),
                        scans: done.Done,
                        failedScans: done.Failed,
                        riskyUnreviewed: own.Count(change => change.Risky && change.Open),
                        jobsUnreviewed: own.Count(change => change.Category == ChangeCategory.Job && !change.Risky && change.Open),
                        serversUnreviewed: own.Count(change => change.Category == ChangeCategory.Server && !change.Risky && change.Open));
                }).ToList())).ToList(),
            totals: new Latest.DashboardTotals(
                jobs: counted.Count(change => change.Category == ChangeCategory.Job && !change.Risky),
                servers: counted.Count(change => change.Category == ChangeCategory.Server && !change.Risky),
                restores: counted.Count(change => change.Category == ChangeCategory.Restore),
                risky: counted.Count(change => change.Risky),
                unreviewed: counted.Count(change => change.Open),
                riskyUnreviewed: counted.Count(change => change.Risky && change.Open)),
            paging: new Latest.PagingInfo(servers.Count, paging.EffectiveOffset, paging.EffectiveLimit),
            timeZone: queries.Zone.DisplayName,
            perDay: days.Select(day =>
            {
                var own = counted.Where(change => change.Day == day).ToList();
                return new Latest.DashboardDay(
                    day: Text(day),
                    jobs: own.Count(change => change.Category == ChangeCategory.Job && !change.Risky),
                    servers: own.Count(change => change.Category == ChangeCategory.Server && !change.Risky),
                    restores: own.Count(change => change.Category == ChangeCategory.Restore),
                    risky: own.Count(change => change.Risky),
                    riskyUnreviewed: own.Count(change => change.Risky && change.Open));
            }).ToList(),
            attention: attention.Take(MaxAttention).Select(group => new Latest.DashboardAttention(
                group.Key.ServerUid, visible[group.Key.ServerUid].Name, visible[group.Key.ServerUid].CompanyName, Text(group.Key.Day), group.Count())).ToList(),
            attentionDays: attention.Count,
            attentionServers: attention.Select(group => group.Key.ServerUid).Distinct().Count(),
            gaps: gaps.Take(MaxGaps).ToList(),
            gapServers: gaps.Select(gap => gap.ServerUid).Distinct().Count());
    }

    /// <summary>The servers with a day on which no scan worked. The days before the first scan of a server are no gap, and today is not over.</summary>
    private async Task<List<Latest.DashboardGap>> GapsAsync(DriftDbContext db, List<ManagedBackupServer> servers, List<DateOnly> days, Dictionary<(Guid Server, DateOnly Day), (int Done, int Failed)> scans)
    {
        var start = queries.StartOf(days[0]);
        var late = servers.Where(server => !scans.ContainsKey((server.Uid, days[0]))).Select(server => server.Uid).ToList();
        var known = late.Count == 0 ? [] : (await db.Scans.AsNoTracking().Where(scan => scan.StartedAt < start && late.Contains(scan.ServerUid)).Select(scan => scan.ServerUid).Distinct().ToListAsync(RequestAborted)).ToHashSet();
        var gaps = new List<Latest.DashboardGap>();
        foreach (var server in servers)
        {
            var own = known.Contains(server.Uid) ? days : days.SkipWhile(day => !scans.ContainsKey((server.Uid, day))).ToList();
            var without = own.Where(day => scans.GetValueOrDefault((server.Uid, day)).Done == 0).ToLookup(day => scans.GetValueOrDefault((server.Uid, day)).Failed > 0);
            foreach (var failed in new[] { true, false })
            {
                var found = without[failed].Where(day => failed || day < queries.Today).ToList();
                if (found.Count > 0)
                    gaps.Add(new Latest.DashboardGap(server.Uid, server.Name, failed, found.Count, Text(found[^1])));
            }
        }

        return gaps.OrderByDescending(gap => gap.LastDay, StringComparer.Ordinal).ThenByDescending(gap => gap.Failed).ThenBy(gap => gap.ServerName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<VeeamActionResult<Latest.ChangePage>> GetChanges(Latest.ChangePageRequest body)
    {
        if (ToQuery(body.Filter, out var query) is { } problem)
            return BadRequest(problem);

        await using var db = await databases.CreateDbContextAsync(RequestAborted);
        var filtered = queries.Filter(db, query);
        var paging = PluginGridPage.ToQuery(body.Offset, body.Limit);
        var total = await filtered.CountAsync(RequestAborted);
        var rows = await Ordered(filtered).Skip(paging.EffectiveOffset).Take(paging.EffectiveLimit).ToListAsync(RequestAborted);
        return new Latest.ChangePage(rows.Select(ToDto).ToList(), new Latest.PagingInfo(total, paging.EffectiveOffset, paging.EffectiveLimit));
    }

    public async Task<VeeamActionResult<Latest.OperationResult>> ReviewChanges(Latest.ReviewRequest body)
    {
        var ids = (body.Ids ?? []).Distinct().ToList();
        if (ids.Count is 0 or > MaxReview)
            return BadRequest($"Choose between 1 and {MaxReview} changes.");
        var comment = body.Comment?.Trim() ?? "";
        if (comment.Length > 1000)
            return BadRequest("The comment can have up to 1000 characters.");

        await using var db = await databases.CreateDbContextAsync(CancellationToken.None);
        var changes = await db.Changes.Where(change => ids.Contains(change.Id) && change.Category != ChangeCategory.Restore).ToListAsync(CancellationToken.None);
        // The first review stays: a second click must not take over the name of who looked at it.
        changes = changes.Where(change => change.ReviewedAt is null == body.Reviewed).ToList();
        if (changes.Count == 0)
            return new Latest.OperationResult(true, "Nothing to change.");

        var user = users.Current?.UserName ?? "";
        foreach (var change in changes)
        {
            change.ReviewedAt = body.Reviewed ? clock.GetUtcNow() : null;
            change.ReviewedBy = body.Reviewed ? user : "";
            change.ReviewComment = body.Reviewed ? comment : "";
        }

        await db.SaveChangesAsync(CancellationToken.None);
        await audit.RecordAsync(new VspcAuditEvent(body.Reviewed ? "changes.reviewed" : "changes.reopened", $"{(body.Reviewed ? "Marked" : "Unmarked")} {changes.Count} configuration change(s) as reviewed."));
        if (body.Reviewed)
        {
            var note = $"Reviewed by {user}. {comment}".Trim();
            // VSPC takes up to 512 characters.
            await alarms.ResolveReviewedAsync(changes.Select(change => change.AlarmId).ToList(), note.Length <= 500 ? note : note[..500], CancellationToken.None);
        }

        return new Latest.OperationResult(true, $"{changes.Count} change(s) updated.");
    }

    public async Task<VeeamActionResult<Latest.ExportFile>> ExportChanges(Latest.ExportRequest body)
    {
        if (ToQuery(body.Filter, out var query) is { } problem)
            return BadRequest(problem);

        await using var db = await databases.CreateDbContextAsync(RequestAborted);
        var filtered = queries.Filter(db, query);
        var total = await filtered.CountAsync(RequestAborted);
        if (total == 0)
            return BadRequest("There is no change to export.");
        if (total > MaxExport)
            return BadRequest($"The export would have {total} changes, and {MaxExport} is the maximum. Choose fewer days or one tenant.");

        var changes = await Ordered(filtered).ToListAsync(RequestAborted);
        var name = $"config-changes-{TimeZoneInfo.ConvertTime(clock.GetUtcNow(), queries.Zone).ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}";
        if (body.Format == Latest.ExportFormat.Csv)
            return new Latest.ExportFile($"{name}.csv", "text/csv", ChangeExport.Csv(changes, queries.Zone));

        var scope = string.Join(", ", new[]
        {
            query.ServerUid is not null ? changes[0].ServerName : null,
            query.CompanyUid is not null ? changes[0].CompanyName : null,
            query.FromDay is { } from ? $"from {Text(from)}" : null,
            query.ToDay is { } to ? $"to {Text(to)}" : null,
        }.Where(part => !string.IsNullOrEmpty(part)));
        return new Latest.ExportFile($"{name}.html", "text/html", ChangeExport.Html(changes, queries.Zone, scope.Length > 0 ? scope : "All backup servers", clock.GetUtcNow()));
    }

    public async Task<VeeamActionResult<Latest.Comparison>> CompareDays(Latest.CompareRequest body)
    {
        if (DriftQueries.ParseDay(body.FromDay) is not { } from || DriftQueries.ParseDay(body.ToDay) is not { } to || from >= to)
            return BadRequest("Choose two days, the earlier one first.");

        var (result, problem) = await queries.CompareAsync(body.ServerUid, from, to, RequestAborted);
        if (result is null)
            return BadRequest(problem);

        return new Latest.Comparison(
            items: result.Items.Select(item => new Latest.CompareItem(
                category: EnumMap.ToDto(item.Category), action: EnumMap.ToDto(item.Action), kind: ConfigCatalog.LabelOf(item.Kind), objectName: item.Name, risky: item.Reasons.Count > 0,
                reasons: item.Reasons.ToList(), fields: EnumMap.ToDto(item.Fields.Take(MaxFields)), fieldCount: item.Fields.Count)).ToList(),
            unchanged: result.Unchanged,
            notes: result.Notes.ToList());
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IQueryable<ChangeRecord> Ordered(IQueryable<ChangeRecord> changes) =>
        changes.OrderByDescending(change => change.OccurredAt).ThenByDescending(change => change.Risky).ThenBy(change => change.Kind).ThenBy(change => change.ObjectName).ThenBy(change => change.Id);

    private static string? ToQuery(Latest.ChangeFilter? filter, out ChangeQuery query)
    {
        query = new ChangeQuery
        {
            Search = filter?.Search?.Trim() ?? "",
            CompanyUid = filter?.CompanyUid,
            ServerUid = filter?.ServerUid,
            Categories = (filter?.Categories ?? []).Select(EnumMap.ToDomain).ToList(),
            OnlyRisky = filter?.OnlyRisky == true,
            OnlyUnreviewed = filter?.OnlyUnreviewed == true,
            FromDay = DriftQueries.ParseDay(filter?.FromDay),
            ToDay = DriftQueries.ParseDay(filter?.ToDay),
        };
        return (!string.IsNullOrEmpty(filter?.FromDay) && query.FromDay is null) || (!string.IsNullOrEmpty(filter?.ToDay) && query.ToDay is null) ? "A day is written like 2026-12-31." : null;
    }

    private static Latest.Change ToDto(ChangeRecord change)
    {
        var fields = DriftQueries.FieldsOf(change);
        return new Latest.Change(
            id: change.Id, serverUid: change.ServerUid, serverName: change.ServerName, companyName: change.CompanyName, occurredAt: change.OccurredAt.UtcDateTime, notBefore: change.NotBefore?.UtcDateTime,
            category: EnumMap.ToDto(change.Category), action: EnumMap.ToDto(change.Action), kind: ConfigCatalog.LabelOf(change.Kind), objectName: change.ObjectName, risky: change.Risky,
            reasons: change.Reasons.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList(), fields: EnumMap.ToDto(fields.Take(MaxFields)), fieldCount: fields.Count,
            initiatedBy: change.InitiatedBy, result: change.Result, reviewedAt: change.ReviewedAt?.UtcDateTime, reviewedBy: change.ReviewedBy, reviewComment: change.ReviewComment);
    }
}
