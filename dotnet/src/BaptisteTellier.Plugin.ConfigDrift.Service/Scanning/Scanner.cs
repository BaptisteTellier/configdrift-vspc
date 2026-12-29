using System.Text.Json;
using System.Text.Json.Nodes;
using BaptisteTellier.Plugin.ConfigDrift.Alarms;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using BaptisteTellier.Plugin.ConfigDrift.Vspc;
using Microsoft.EntityFrameworkCore;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

/// <summary>
/// Reads one backup server, compares it with the last scan and stores what changed. Everything of a scan is saved in one
/// transaction: a crash repeats the comparison, and never loses or doubles a change.
/// </summary>
public sealed class Scanner(
    ConfigReader reader, IDbContextFactory<DriftDbContext> databases, DriftAlarmPublisher alarms, IPluginSettings<DriftSettings> settings, TimeProvider clock, ILogger<Scanner> logger)
{
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(20);

    /// <summary>The first scan also shows the restores of the last days, whose sessions the server still has.</summary>
    private static readonly TimeSpan FirstRestores = TimeSpan.FromDays(7);

    /// <summary>A restore that runs is read again until it ends, but not forever.</summary>
    private static readonly TimeSpan MaxOpenRestore = TimeSpan.FromDays(3);

    /// <summary>Ends the scan as completed or failed. It throws only when the service stops or the store is not usable.</summary>
    public async Task ScanAsync(Guid scanId, ManagedBackupServer server, CancellationToken ct)
    {
        await using var db = await databases.CreateDbContextAsync(ct);
        var scan = await db.Scans.SingleAsync(row => row.Id == scanId, ct);
        scan.State = ScanState.Running;
        scan.StartedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);

        var last = await db.Scans.AsNoTracking().Where(row => row.ServerUid == server.Uid && row.State == ScanState.Completed).OrderByDescending(row => row.StartedAt).FirstOrDefaultAsync(ct);
        var known = await db.Versions.Where(version => version.ServerUid == server.Uid && version.ValidTo == null).ToListAsync(ct);
        var kinds = await db.Kinds.Where(kind => kind.ServerUid == server.Uid).ToDictionaryAsync(kind => kind.Kind, ct);
        var openRestores = await db.Changes.Where(change => change.ServerUid == server.Uid && !change.Finished).ToListAsync(ct);

        ServerConfiguration read;
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(MaxDuration);
        try
        {
            var kindsWithObjects = known.Select(version => version.Kind).ToHashSet();
            read = await reader.ReadAsync(server.AgentUid, RestoresSince(last, openRestores, scan.StartedAt), kindsWithObjects.Contains, limited.Token);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The scan of backup server {ServerUid} failed.", server.Uid);
            scan.State = ScanState.Failed;
            scan.FinishedAt = clock.GetUtcNow();
            scan.Error = Explain(exception);
            await db.SaveChangesAsync(ct);
            return;
        }

        var shape = $"{read.ApiVersion}/{ConfigCatalog.Version}";
        var notes = read.Gaps.ToList();
        var changes = new List<ChangeRecord>();
        var names = Names(known, read);

        foreach (var (kindId, objects) in read.Objects)
        {
            var kind = ConfigCatalog.Find(kindId)!;
            var before = known.Where(version => version.Kind == kindId).ToDictionary(version => version.ObjectId);
            kinds.TryGetValue(kindId, out var state);

            // The backup server itself has the same few fields in every revision, and its upgrade is the change to show.
            var comparable = state is not null && (state.Shape == shape || kindId == ConfigCatalog.Server);
            if (state is not null && !comparable)
                notes.Add($"{kind.Label}: read anew after an update. Changes since the last scan are not known.");

            foreach (var current in objects)
            {
                before.Remove(current.Id, out var old);
                var body = current.Body.ToJsonString();
                if (old is not null && old.Body == body && old.Shape == shape && old.Name == current.Name)
                    continue;

                if (comparable)
                {
                    var fields = old is null ? [] : ConfigDiff.Compare(JsonNode.Parse(old.Body), current.Body, names);
                    if (old is null)
                        changes.Add(ToChange(scan, last, server, kind, ChangeAction.Added, current.Name, [], current.Body));
                    else if (fields.Count > 0)
                        changes.Add(ToChange(scan, last, server, kind, ChangeAction.Changed, current.Name, fields, current.Body));
                    else if (old.Shape == shape)
                        continue; // Only the order or an empty field differs.
                }

                if (old is not null)
                    old.ValidTo = scan.StartedAt;
                db.Versions.Add(new ObjectVersion
                {
                    ServerUid = server.Uid, Kind = kindId, ObjectId = Cut(current.Id, 256), Name = Cut(current.Name, 512), Shape = shape, Body = body, ValidFrom = scan.StartedAt,
                });
            }

            foreach (var gone in before.Values)
            {
                gone.ValidTo = scan.StartedAt;
                if (comparable)
                    changes.Add(ToChange(scan, last, server, kind, ChangeAction.Removed, gone.Name, [], null));
            }

            if (state is null)
                db.Kinds.Add(new KindState { ServerUid = server.Uid, Kind = kindId, Shape = shape, FirstReadAt = scan.StartedAt });
            else
                state.Shape = shape;
        }

        await AddRestoresAsync(db, scan, server, read.Restores ?? [], changes, ct);
        CloseLostRestores(openRestores, scan.StartedAt);

        db.Changes.AddRange(changes);
        scan.State = ScanState.Completed;
        scan.FinishedAt = clock.GetUtcNow();
        scan.Baseline = last is null;
        scan.Changes = changes.Count;
        scan.Notes = string.Join("\n", notes);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Scan of backup server {ServerUid}: {Changes} change(s), {Risky} risky, {Notes} note(s).", server.Uid, changes.Count, changes.Count(change => change.Risky), notes.Count);

        if (settings.Get(PluginOwners.Provider).RaiseAlarms)
            await alarms.RaiseAsync(changes, ct);
    }

    private static DateTimeOffset RestoresSince(ScanRecord? last, List<ChangeRecord> open, DateTimeOffset now)
    {
        // A little earlier than the last scan, for clocks that differ. A session that is known already is not added twice.
        var since = last is null ? now - FirstRestores : last.StartedAt.AddMinutes(-10);
        foreach (var restore in open.Where(restore => restore.OccurredAt < since && restore.OccurredAt > now - MaxOpenRestore))
            since = restore.OccurredAt.AddMinutes(-1);
        return since;
    }

    private static async Task AddRestoresAsync(
        DriftDbContext db, ScanRecord scan, ManagedBackupServer server, IReadOnlyList<RestoreSession> restores, List<ChangeRecord> changes, CancellationToken ct)
    {
        var ids = restores.Select(restore => restore.Id).ToList();
        var known = await db.Changes.Where(change => ids.Contains(change.Id)).ToDictionaryAsync(change => change.Id, ct);
        foreach (var restore in restores.DistinctBy(restore => restore.Id))
        {
            var result = Cut(restore.Result is "None" ? restore.Finished ? "Finished" : "Running" : restore.Message.Length > 0 && restore.Result != "Success" ? $"{restore.Result}: {restore.Message}" : restore.Result, 1000);
            if (known.TryGetValue(restore.Id, out var row))
            {
                row.Finished = restore.Finished;
                row.Result = result;
                continue;
            }

            changes.Add(new ChangeRecord
            {
                Id = restore.Id,
                ScanId = scan.Id,
                ServerUid = server.Uid,
                ServerName = Cut(server.Name, 256),
                CompanyUid = server.OrganizationUid,
                CompanyName = Cut(server.CompanyName, 256),
                OccurredAt = restore.CreatedAt,
                Category = ChangeCategory.Restore,
                Action = ChangeAction.Restored,
                Kind = ConfigCatalog.Restore,
                ObjectName = Cut(restore.Name.Contains(restore.Type, StringComparison.OrdinalIgnoreCase) ? restore.Name : $"{restore.Type}: {restore.Name}", 512),
                Risky = false,
                InitiatedBy = Cut(restore.InitiatedBy, 256),
                Finished = restore.Finished,
                Result = result,
            });
        }
    }

    private static void CloseLostRestores(List<ChangeRecord> open, DateTimeOffset now)
    {
        foreach (var restore in open.Where(restore => !restore.Finished && restore.OccurredAt <= now - MaxOpenRestore))
        {
            restore.Finished = true;
            restore.Result = "Still running after 3 days. The plugin stopped following it.";
        }
    }

    private static ChangeRecord ToChange(
        ScanRecord scan, ScanRecord? last, ManagedBackupServer server, ConfigKind kind, ChangeAction action, string name, IReadOnlyList<FieldChange> fields, JsonObject? body)
    {
        var reasons = RiskRules.Of(kind.Id, action, name, fields, body);
        return new ChangeRecord
        {
            Id = Guid.NewGuid(),
            ScanId = scan.Id,
            ServerUid = server.Uid,
            ServerName = Cut(server.Name, 256),
            CompanyUid = server.OrganizationUid,
            CompanyName = Cut(server.CompanyName, 256),
            OccurredAt = scan.StartedAt,
            NotBefore = last?.StartedAt,
            Category = kind.Category,
            Action = action,
            Kind = kind.Id,
            ObjectName = Cut(name, 512),
            Risky = reasons.Count > 0,
            Reasons = string.Join("\n", reasons),
            Fields = JsonSerializer.Serialize(fields),
        };
    }

    /// <summary>The names behind the ids, of before and of now: the repository that a job left may be gone.</summary>
    private static Dictionary<string, string> Names(IEnumerable<ObjectVersion> known, ServerConfiguration read)
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var version in known.Where(version => version.ObjectId.Length > 0))
            names[version.ObjectId] = version.Name;
        foreach (var current in read.Objects.Values.SelectMany(objects => objects).Where(current => current.Id.Length > 0))
            names[current.Id] = current.Name;
        return names;
    }

    private static string Explain(Exception exception) => exception switch
    {
        VbrUnavailableException => Cut(exception.Message, 1000),
        OperationCanceledException => $"The scan took longer than {MaxDuration.TotalMinutes:0} minutes and was stopped.",
        _ => "The scan failed because of an internal error. The plugin log has the details.",
    };

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}
