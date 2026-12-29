using BaptisteTellier.Plugin.ConfigDrift.Settings;
using Veeam.VSPC.Plugin.SDK.Audit;
using Veeam.VSPC.Plugin.SDK.Scoping;
using Veeam.VSPC.Plugin.SDK.Settings;
using Veeam.VSPC.Plugin.SDK.WebUi;
using Latest = BaptisteTellier.Plugin.ConfigDrift.WebUi.Api.v_latest.Models;

namespace BaptisteTellier.Plugin.ConfigDrift.WebUi.Api;

public sealed class SettingsControllerImpl(IPluginSettings<DriftSettings> settings, IVspcAuditLog audit) : CVeeamControllerImplementationBase
{
    public Task<VeeamActionResult<Latest.PluginSettings>> GetSettings() => Task.FromResult<VeeamActionResult<Latest.PluginSettings>>(ToDto(settings.Get(PluginOwners.Provider)));

    public async Task<VeeamActionResult<Latest.PluginSettings>> SaveSettings(Latest.PluginSettings body)
    {
        if (body.IntervalHours is < 1 or > 24)
            return BadRequest("The interval is between 1 and 24 hours.");
        if (body.KeepDays is < 7 or > 1825)
            return BadRequest("The history is kept between 7 and 1825 days.");

        var diff = new VspcAuditDiff();
        var saved = await settings.UpdateAsync(PluginOwners.Provider, changed =>
        {
            diff.Track("Scheduled scans", changed.ScheduleEnabled, body.ScheduleEnabled).Track("Hours between scans", changed.IntervalHours, body.IntervalHours)
                .Track("Days of history", changed.KeepDays, body.KeepDays).Track("Raise alarms", changed.RaiseAlarms, body.RaiseAlarms);
            changed.ScheduleEnabled = body.ScheduleEnabled;
            changed.IntervalHours = body.IntervalHours;
            changed.KeepDays = body.KeepDays;
            changed.RaiseAlarms = body.RaiseAlarms;
        }, CancellationToken.None);
        if (diff.HasChanges)
            await audit.RecordAsync(diff.ToEvent("settings.changed", "Config Drift settings"));
        return ToDto(saved);
    }

    public Task<VeeamActionResult<Latest.PortalMenu>> GetPortalMenu() => Task.FromResult<VeeamActionResult<Latest.PortalMenu>>(ToMenu(settings.Get(PluginOwners.Provider)));

    public async Task<VeeamActionResult<Latest.PortalMenu>> SavePortalMenu(Latest.PortalMenu body)
    {
        var diff = new VspcAuditDiff();
        var saved = await settings.UpdateAsync(PluginOwners.Provider, changed =>
        {
            diff.Track("Dashboard in the portal menu", changed.DashboardInPortalMenu, body.Dashboard).Track("Changes in the portal menu", changed.ChangesInPortalMenu, body.Changes)
                .Track("Compare in the portal menu", changed.CompareInPortalMenu, body.Compare).Track("Servers in the portal menu", changed.ServersInPortalMenu, body.Servers);
            changed.DashboardInPortalMenu = body.Dashboard;
            changed.ChangesInPortalMenu = body.Changes;
            changed.CompareInPortalMenu = body.Compare;
            changed.ServersInPortalMenu = body.Servers;
        }, CancellationToken.None);
        if (diff.HasChanges)
            await audit.RecordAsync(diff.ToEvent("settings.changed", "Config Drift settings"));
        return ToMenu(saved);
    }

    private static Latest.PluginSettings ToDto(DriftSettings current) =>
        new(scheduleEnabled: current.ScheduleEnabled, intervalHours: current.IntervalHours, keepDays: current.KeepDays, raiseAlarms: current.RaiseAlarms);

    private static Latest.PortalMenu ToMenu(DriftSettings current) =>
        new(dashboard: current.DashboardInPortalMenu, changes: current.ChangesInPortalMenu, compare: current.CompareInPortalMenu, servers: current.ServersInPortalMenu);
}
