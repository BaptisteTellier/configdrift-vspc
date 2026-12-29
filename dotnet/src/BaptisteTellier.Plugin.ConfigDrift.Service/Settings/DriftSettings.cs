namespace BaptisteTellier.Plugin.ConfigDrift.Settings;

/// <summary>What an administrator configures. The SDK keeps it under the data root of the plugin. It holds no secret.</summary>
public sealed class DriftSettings
{
    public bool ScheduleEnabled { get; set; } = true;

    public int IntervalHours { get; set; } = 4;

    /// <summary>How long the changes and the old versions of the configuration are kept.</summary>
    public int KeepDays { get; set; } = 365;

    public bool RaiseAlarms { get; set; } = true;

    /// <summary>The servers that are not scanned. The exceptions are stored, so that the server of a new customer is scanned without anyone thinking of it.</summary>
    public List<Guid> ExcludedServers { get; set; } = [];

    // The pages that have an entry in the Home menu of the portal. The menu of the plugin itself always has them all.
    public bool DashboardInPortalMenu { get; set; } = true;
    public bool ChangesInPortalMenu { get; set; } = true;
    public bool CompareInPortalMenu { get; set; } = true;
    public bool ServersInPortalMenu { get; set; } = true;
}
