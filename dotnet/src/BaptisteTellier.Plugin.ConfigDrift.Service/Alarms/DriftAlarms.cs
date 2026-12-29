using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using Microsoft.EntityFrameworkCore;
using Veeam.VSPC.Plugin.SDK.Alarms;

namespace BaptisteTellier.Plugin.ConfigDrift.Alarms;

public sealed class DriftAlarms : IPluginAlarmTemplateSource
{
    /// <summary>Stable across versions: an activation refers to it.</summary>
    public const string RiskyTemplateId = "configdrift.risky-change";

    public const string RiskyName = "Backup server configuration has a risky change";

    public IReadOnlyList<PluginAlarmTemplate> Build() =>
    [
        new PluginAlarmTemplate(
            TemplateId: RiskyTemplateId,
            Name: RiskyName,
            KnowledgeSummary: "The configuration of a Veeam Backup & Replication server changed in a way that weakens the protection.",
            KnowledgeCause: "For example, a job was deleted or disabled, a retention became shorter, or an immutability or an encryption was turned off.",
            KnowledgeResolution: "Open the Config Drift plugin and look at the change. If it was intended, mark it as reviewed, which resolves the alarm. If not, set the configuration back."),
    ];
}

/// <summary>One alarm for each risky change, until somebody reviews it.</summary>
public sealed class DriftAlarmPublisher(IPluginAlarmReporter alarms, IDbContextFactory<DriftDbContext> databases, ILogger<DriftAlarmPublisher> logger)
{
    /// <summary>More risky changes than this in one scan share one alarm: nobody reads a hundred.</summary>
    public const int MaxSingle = 10;

    public async Task RaiseAsync(IReadOnlyList<ChangeRecord> changes, CancellationToken ct)
    {
        var risky = changes.Where(change => change.Risky).ToList();
        if (risky.Count == 0)
            return;

        foreach (var group in risky.Count > MaxSingle ? [risky] : risky.Select(change => new List<ChangeRecord> { change }))
        {
            var first = group[0];
            // VSPC drops an id that has a ':'.
            var id = $"{DriftAlarms.RiskyTemplateId}.{(group.Count > 1 ? first.ScanId : first.Id):N}";
            try
            {
                await alarms.ActivateAsync(
                    activationId: id,
                    templateId: DriftAlarms.RiskyTemplateId,
                    name: DriftAlarms.RiskyName,
                    severity: PluginAlarmSeverity.Warning,
                    description: group.Count > 1
                        ? $"{group.Count} risky changes on {first.ServerName}."
                        : $"{first.ServerName}, {ConfigCatalog.LabelOf(first.Kind).ToLowerInvariant()} {first.ObjectName}: {first.Reasons.Replace("\n", " ")}",
                    objectId: first.ServerUid.ToString(),
                    objectName: first.ServerName,
                    objectType: "Backup server",
                    organizationUid: first.CompanyUid.ToString(),
                    ct: ct);

                var ids = group.Select(change => change.Id).ToList();
                await using var db = await databases.CreateDbContextAsync(ct);
                await db.Changes.Where(change => ids.Contains(change.Id)).ExecuteUpdateAsync(update => update.SetProperty(change => change.AlarmId, id), ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // The change is stored and on the dashboard. A lost alarm must not turn the scan into a failure.
                logger.LogWarning(exception, "The alarm {AlarmId} could not be raised.", id);
            }
        }
    }

    /// <summary>Resolves the alarms that have no change left to review.</summary>
    public async Task ResolveReviewedAsync(IReadOnlyCollection<string> alarmIds, string comment, CancellationToken ct)
    {
        await using var db = await databases.CreateDbContextAsync(ct);
        foreach (var id in alarmIds.Where(id => id.Length > 0).Distinct())
        {
            if (await db.Changes.AnyAsync(change => change.AlarmId == id && change.ReviewedAt == null, ct))
                continue;

            try
            {
                await alarms.ResolveAsync(id, comment: comment, ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(exception, "The alarm {AlarmId} could not be resolved.", id);
            }
        }
    }
}
