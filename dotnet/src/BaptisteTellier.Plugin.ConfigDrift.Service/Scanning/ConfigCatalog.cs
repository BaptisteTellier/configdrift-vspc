using System.Text.Json.Nodes;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

/// <summary>What a change is about. The colors of the pages follow it.</summary>
public enum ChangeCategory
{
    Job,
    Server,
    Restore,
}

/// <summary>One kind of object of a backup server: where the REST API lists it, and how a person calls it.</summary>
/// <param name="Id">Stored with every object. Never change it.</param>
public sealed record ConfigKind(string Id, string Resource, string Label, ChangeCategory Category, bool IsList = true)
{
    /// <summary>Only these fields count. Empty: all but the ones that change by themselves.</summary>
    public IReadOnlySet<string> OnlyFields { get; init; } = new HashSet<string>();
}

/// <summary>One object as it was read, without what changes by itself.</summary>
public sealed record ConfigObject(string Kind, string Id, string Name, JsonObject Body);

public static class ConfigCatalog
{
    /// <summary>Raise it when the kinds or the ignored fields change: the next scan then learns the configuration again, instead of reporting the difference.</summary>
    public const int Version = 1;

    public const string Jobs = "job";
    public const string Repositories = "repository";
    public const string ScaleOutRepositories = "scale-out-repository";
    public const string ProtectionGroups = "protection-group";
    public const string Users = "user";
    public const string GlobalExclusions = "global-exclusion";
    public const string ConfigurationBackup = "configuration-backup";
    public const string Malware = "malware-detection";
    public const string Analyzer = "security-analyzer";
    public const string License = "license";
    public const string Server = "backup-server";

    /// <summary>What the page shows for a restore, which is a session and no configuration.</summary>
    public const string Restore = "restore";

    public static readonly IReadOnlyList<ConfigKind> Kinds =
    [
        new(Jobs, "jobs", "Job", ChangeCategory.Job),
        new(ProtectionGroups, "agents/protectionGroups", "Protection group", ChangeCategory.Job),
        new(GlobalExclusions, "globalExclusions/vm", "Global VM exclusion", ChangeCategory.Job),
        new(Server, "serverInfo", "Backup server", ChangeCategory.Server, IsList: false) { OnlyFields = new HashSet<string> { "name", "buildVersion", "patches", "databaseVendor", "sqlServerEdition", "sqlServerVersion", "platform" } },
        new("managed-server", "backupInfrastructure/managedServers", "Managed server", ChangeCategory.Server),
        new("proxy", "backupInfrastructure/proxies", "Backup proxy", ChangeCategory.Server),
        new(Repositories, "backupInfrastructure/repositories", "Backup repository", ChangeCategory.Server),
        new(ScaleOutRepositories, "backupInfrastructure/scaleOutRepositories", "Scale-out repository", ChangeCategory.Server),
        new("external-repository", "backupInfrastructure/externalRepositories", "External repository", ChangeCategory.Server),
        new("wan-accelerator", "backupInfrastructure/wanAccelerators", "WAN accelerator", ChangeCategory.Server),
        new("mount-server", "backupInfrastructure/mountServers", "Mount server", ChangeCategory.Server),
        new("high-availability", "highAvailabilityCluster", "High availability cluster", ChangeCategory.Server, IsList: false),
        new(ConfigurationBackup, "configBackup", "Configuration backup", ChangeCategory.Server, IsList: false),
        new("general-options", "generalOptions", "General options", ChangeCategory.Server, IsList: false),
        new("traffic-rules", "trafficRules", "Network traffic rules", ChangeCategory.Server, IsList: false),
        new(Malware, "malwareDetection/settings/general", "Malware detection", ChangeCategory.Server, IsList: false),
        new(Analyzer, "securityAnalyzer/schedule", "Security & Compliance Analyzer", ChangeCategory.Server, IsList: false),
        new("security-settings", "security/settings", "Security settings", ChangeCategory.Server, IsList: false),
        new(Users, "security/users", "User or group", ChangeCategory.Server),
        new("role", "security/roles", "Role", ChangeCategory.Server),
        new("credentials", "credentials", "Credentials", ChangeCategory.Server),
        new("cloud-credentials", "cloudCredentials", "Cloud credentials", ChangeCategory.Server),
        new("encryption-password", "encryptionPasswords", "Encryption password", ChangeCategory.Server),
        new("kms-server", "kmsServers", "KMS server", ChangeCategory.Server),
        new(License, "license", "License", ChangeCategory.Server, IsList: false)
        {
            OnlyFields = new HashSet<string>
            {
                "status", "type", "edition", "licensedTo", "expirationDate", "supportExpirationDate", "package", "licensedInstancesNumber", "licensedSocketsNumber", "licensedCapacityTb",
                "socketLicenseSummary", "instanceLicenseSummary", "capacityLicenseSummary",
            },
        },
    ];

    private static readonly Dictionary<string, ConfigKind> ById = Kinds.ToDictionary(kind => kind.Id);

    public static ConfigKind? Find(string id) => ById.GetValueOrDefault(id);

    public static string LabelOf(string id) => id == Restore ? "Restore" : Find(id)?.Label ?? id;

    /// <summary>
    /// What a backup server changes without anybody touching the configuration, such as the size of a machine in a job.
    /// Each of them would show a change at every scan.
    /// </summary>
    private static readonly HashSet<string> Volatile = new(StringComparer.OrdinalIgnoreCase)
    {
        "state", "states", "status", "size", "sizeBytes", "powerState", "updatesState", "autoUpdateDeadline", "resourceTags", "vmCount", "isOutOfDate", "outOfDate", "isOnline",
        "lastSuccessfulBackup", "lastRun", "nextRun", "lastResult", "lastSessionId", "lastRescanTime", "nextRescanTime", "lastConnected", "lastContactTime", "lastConnectionCheckTime",
        "lastSessionTime", "connectionStatus", "malwareStatus", "progress", "progressPercent", "usn", "sessionId", "freeGB", "usedSpaceGB", "capacityGB",
    };

    /// <summary>A read never has these. If a revision ever gives one, it must not reach the database.</summary>
    private static readonly HashSet<string> Secret = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "rootPassword", "passphrase", "privateKey", "secret", "secretKey", "sharedKey", "token", "accessToken", "refreshToken", "apiKey", "clientSecret", "handshakeCode",
    };

    public static ConfigObject ToObject(ConfigKind kind, JsonObject source)
    {
        var body = (JsonObject)Clean(source, kind.OnlyFields, isRoot: true)!;
        var id = kind.IsList ? Text(source, "id") ?? NameOf(source) ?? "" : "";
        return new ConfigObject(kind.Id, id, NameOf(source) ?? kind.Label, body);
    }

    private static string? NameOf(JsonObject source) =>
        Text(source, "name") ?? Text(source, "username") ?? Text(source, "hint") ?? (source["inventoryObject"] as JsonObject is { } inner ? Text(inner, "name") : null) ?? Text(source, "description");

    private static string? Text(JsonObject source, string name) =>
        source[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;

    private static JsonNode? Clean(JsonNode? node, IReadOnlySet<string> only, bool isRoot)
    {
        switch (node)
        {
            case JsonObject source:
                var result = new JsonObject();
                // Sorted, so that the same configuration is always the same text.
                foreach (var (name, value) in source.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    var wanted = isRoot && only.Count > 0;
                    if (Secret.Contains(name) || (wanted && !only.Contains(name)) || (!wanted && Volatile.Contains(name)) || (only.Count > 0 && IsUsage(name)))
                        continue;
                    result[name] = Clean(value, only, isRoot: false);
                }

                return result;
            case JsonArray items:
                return new JsonArray(items.Select(item => Clean(item, only, isRoot: false)).ToArray());
            default:
                return node?.DeepClone();
        }
    }

    /// <summary>The part of a license that follows the use of it.</summary>
    private static bool IsUsage(string name) =>
        name.StartsWith("used", StringComparison.OrdinalIgnoreCase) || name.StartsWith("remaining", StringComparison.OrdinalIgnoreCase) || name.StartsWith("exceeded", StringComparison.OrdinalIgnoreCase)
        || name is "workload" or "objects" or "newInstancesNumber" or "rentalInstancesNumber" or "promoInstancesNumber";
}
