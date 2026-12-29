namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

/// <summary>
/// The session types that bring data back or switch to a replica, with the names a person expects. The names of the types
/// are those of the VBR REST API. A session of any other type is no restore.
/// </summary>
public static class RestoreSessions
{
    public static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["RestoreVm"] = "VM restore",
        ["InstantRecovery"] = "Instant Recovery",
        ["FirstClassDiskInstantRestore"] = "Instant disk recovery",
        ["InstantDiskRecovery"] = "Instant disk recovery",
        ["DiskRestore"] = "Disk restore",
        ["AzureInstantRecovery"] = "Instant Recovery to Azure",
        ["FileInstantRecovery"] = "Instant file share recovery",
        ["FileLevelRestore"] = "File-level restore",
        ["LinuxFileLevelRestore"] = "File-level restore",
        ["VmFileRestore"] = "VM files restore",
        ["ApplicationLevelRestore"] = "Application item restore",
        ["CloudDirectorVmRestore"] = "Cloud Director VM restore",
        ["CloudDirectorVAppRestore"] = "Cloud Director vApp restore",
        ["EntraIdRestore"] = "Entra ID restore",
        ["EntraIdRestoreFromCopy"] = "Entra ID restore",
        ["AdForestRestore"] = "Active Directory forest restore",
        ["NasRestore"] = "File share restore",
        ["EndpointRestore"] = "Agent restore",
        ["RestoreAgentVolumes"] = "Agent volume restore",
        ["RestoreRecoveryApplianceVolumes"] = "Agent volume restore",
        ["OciVmRestore"] = "VM restore to OCI",
        ["PublishBackupContentViaMount"] = "Backup content published",
        ["PublishBackupContentViaNfs"] = "Backup content published",
        ["OracleRMANRestore"] = "Oracle restore",
        ["SapHanaBackintRestore"] = "SAP HANA restore",
        ["SapOracleBackintRestore"] = "SAP on Oracle restore",
        ["MSSQLPluginRestore"] = "SQL Server restore",
        ["DB2PluginRestore"] = "Db2 restore",
        ["SapMaxDBRestore"] = "SAP MaxDB restore",
        ["Failover"] = "Failover",
        ["PlannedFailover"] = "Planned failover",
        ["PermanentFailover"] = "Permanent failover",
        ["FailoverPlan"] = "Failover plan",
        ["Failback"] = "Failback",
    };
}

/// <summary>A restore on the backup server. The API gives the user since version 13.</summary>
public sealed record RestoreSession(Guid Id, string Type, string Name, DateTimeOffset CreatedAt, bool Finished, string Result, string Message, string InitiatedBy);
