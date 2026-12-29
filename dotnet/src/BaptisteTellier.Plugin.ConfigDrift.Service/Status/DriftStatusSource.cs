using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Settings;
using Veeam.VSPC.Plugin.SDK.Scheduling;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;
using Veeam.VSPC.Plugin.SDK.Status;

namespace BaptisteTellier.Plugin.ConfigDrift.Status;

/// <summary>
/// The state on the plugin card. It reads local state only, because VSPC asks every five seconds. A backup server that could
/// not be scanned is not a problem of the plugin: the dashboard shows it.
/// </summary>
public sealed class DriftStatusSource(IPluginSettings<DriftSettings> settings, IPluginJobStatusStore jobs) : IPluginStatusSource
{
    public const string ScheduleFailedCode = "configdrift.schedule-failed";

    public ValueTask<PluginStatusReport> GetStatusAsync(CancellationToken ct = default)
    {
        if (jobs.Get(nameof(ScheduledScanJob)) is { LastError: { Length: > 0 } error } job)
        {
            return ValueTask.FromResult(new PluginStatusReport(
                PluginConfigurationStatus.ConfiguredWithIssues, "The scheduled scans do not start.", [new PluginStatusIssue(ScheduleFailedCode, error, PluginIssueLevel.Error, job.LastRunAt)]));
        }

        var current = settings.Get(PluginOwners.Provider);
        return ValueTask.FromResult(PluginStatusReport.Configured(current.ScheduleEnabled ? $"Each backup server is scanned every {current.IntervalHours} hour(s)." : "Scans run on demand. The schedule is off."));
    }
}
