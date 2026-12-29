using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using Microsoft.EntityFrameworkCore;

namespace BaptisteTellier.Plugin.ConfigDrift.Storage;

/// <summary>Which changes a page wants. Days are days of the VSPC server.</summary>
public sealed record ChangeQuery
{
    public string Search { get; init; } = "";
    public Guid? CompanyUid { get; init; }
    public Guid? ServerUid { get; init; }
    public IReadOnlyList<ChangeCategory> Categories { get; init; } = [];
    public bool OnlyRisky { get; init; }
    public bool OnlyUnreviewed { get; init; }
    public DateOnly? FromDay { get; init; }
    public DateOnly? ToDay { get; init; }
}

public sealed record ComparedObject(ChangeCategory Category, ChangeAction Action, string Kind, string Name, IReadOnlyList<string> Reasons, IReadOnlyList<FieldChange> Fields);

public sealed record ComparisonResult(IReadOnlyList<ComparedObject> Items, int Unchanged, IReadOnlyList<string> Notes);

/// <summary>What the pages read from the store.</summary>
public sealed class DriftQueries(IDbContextFactory<DriftDbContext> databases, TimeProvider clock)
{
    public TimeZoneInfo Zone => clock.LocalTimeZone;

    public DateOnly Today => DayOf(clock.GetUtcNow());

    public DateOnly DayOf(DateTimeOffset time) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, Zone).DateTime);

    /// <summary>The first moment of a day. The day that the change to summer time starts can begin an hour later.</summary>
    public DateTimeOffset StartOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        if (Zone.IsInvalidTime(midnight))
            midnight = midnight.AddHours(1);
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight)).ToUniversalTime();
    }

    public static DateOnly? ParseDay(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public IQueryable<ChangeRecord> Filter(DriftDbContext db, ChangeQuery query)
    {
        var changes = db.Changes.AsNoTracking();
        if (query.CompanyUid is { } company)
            changes = changes.Where(change => change.CompanyUid == company);
        if (query.ServerUid is { } server)
            changes = changes.Where(change => change.ServerUid == server);
        if (query.Categories.Count > 0)
            changes = changes.Where(change => query.Categories.Contains(change.Category));
        if (query.OnlyRisky)
            changes = changes.Where(change => change.Risky);
        // A restore is a fact and nothing to approve, so it never waits for a review.
        if (query.OnlyUnreviewed)
            changes = changes.Where(change => change.ReviewedAt == null && change.Category != ChangeCategory.Restore);
        if (query.FromDay is { } from)
        {
            var start = StartOf(from);
            changes = changes.Where(change => change.OccurredAt >= start);
        }

        if (query.ToDay is { } to)
        {
            var end = StartOf(to.AddDays(1));
            changes = changes.Where(change => change.OccurredAt < end);
        }

        if (query.Search.Length > 0)
        {
            var pattern = $"%{query.Search.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
            changes = changes.Where(change => EF.Functions.Like(change.ObjectName, pattern, @"\") || EF.Functions.Like(change.ServerName, pattern, @"\")
                || EF.Functions.Like(change.CompanyName, pattern, @"\") || EF.Functions.Like(change.InitiatedBy, pattern, @"\"));
        }

        return changes;
    }

    /// <summary>The configuration of a server at the end of two days, compared.</summary>
    public async Task<(ComparisonResult? Result, string Problem)> CompareAsync(Guid serverUid, DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var db = await databases.CreateDbContextAsync(ct);
        var first = await db.Scans.AsNoTracking().Where(scan => scan.ServerUid == serverUid && scan.State == ScanState.Completed).OrderBy(scan => scan.StartedAt).FirstOrDefaultAsync(ct);
        var (start, end) = (StartOf(from.AddDays(1)), StartOf(to.AddDays(1)));
        if (first is null)
            return (null, "This backup server has not been scanned yet.");
        if (first.StartedAt >= start)
            return (null, $"The first scan of this backup server was on {DayOf(first.StartedAt):yyyy-MM-dd}. Choose this day or a later one.");

        var before = await AtAsync(db, serverUid, start, ct);
        var after = await AtAsync(db, serverUid, end, ct);
        var names = before.Values.Concat(after.Values).Where(version => version.ObjectId.Length > 0).GroupBy(version => version.ObjectId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last().Name, StringComparer.OrdinalIgnoreCase);

        var items = new List<ComparedObject>();
        var notes = new SortedSet<string>(StringComparer.Ordinal);
        var unchanged = 0;
        var firstRead = await db.Kinds.AsNoTracking().Where(kind => kind.ServerUid == serverUid).ToDictionaryAsync(kind => kind.Kind, kind => kind.FirstReadAt, ct);
        foreach (var key in before.Keys.Union(after.Keys))
        {
            var (old, current) = (before.GetValueOrDefault(key), after.GetValueOrDefault(key));
            var kind = ConfigCatalog.Find(key.Kind);
            if (kind is null)
                continue;

            // Read for the first time between the two days, such as after an upgrade: not known is not added.
            if (old is null && firstRead.TryGetValue(key.Kind, out var known) && known >= start)
            {
                notes.Add($"{kind.Label}: not read yet on {from:yyyy-MM-dd}.");
                continue;
            }

            if (old is not null && current is not null && old.Shape != current.Shape && key.Kind != ConfigCatalog.Server)
            {
                notes.Add($"{kind.Label}: an update between the two days changed how it is read, so it cannot be compared.");
                continue;
            }

            var body = current is null ? null : JsonNode.Parse(current.Body) as JsonObject;
            var fields = old is null || current is null ? [] : ConfigDiff.Compare(JsonNode.Parse(old.Body), body, names);
            if (old is not null && current is not null && fields.Count == 0)
            {
                unchanged++;
                continue;
            }

            var action = old is null ? ChangeAction.Added : current is null ? ChangeAction.Removed : ChangeAction.Changed;
            var name = (current ?? old)!.Name;
            items.Add(new ComparedObject(kind.Category, action, kind.Id, name, RiskRules.Of(kind.Id, action, name, fields, body), fields));
        }

        return (new ComparisonResult(
            items.OrderByDescending(item => item.Reasons.Count > 0).ThenBy(item => item.Category).ThenBy(item => item.Kind, StringComparer.Ordinal).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            unchanged, notes.ToList()), "");
    }

    private static async Task<Dictionary<(string Kind, string Id), ObjectVersion>> AtAsync(DriftDbContext db, Guid serverUid, DateTimeOffset moment, CancellationToken ct) =>
        (await db.Versions.AsNoTracking().Where(version => version.ServerUid == serverUid && version.ValidFrom < moment && (version.ValidTo == null || version.ValidTo >= moment)).ToListAsync(ct))
        .GroupBy(version => (version.Kind, version.ObjectId)).ToDictionary(group => group.Key, group => group.OrderBy(version => version.ValidFrom).Last());

    public static IReadOnlyList<FieldChange> FieldsOf(ChangeRecord change) => JsonSerializer.Deserialize<List<FieldChange>>(change.Fields) ?? [];
}
