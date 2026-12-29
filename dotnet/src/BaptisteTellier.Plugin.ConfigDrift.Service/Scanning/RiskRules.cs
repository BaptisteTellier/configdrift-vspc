using System.Globalization;
using System.Text.Json.Nodes;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

public enum ChangeAction
{
    Added,
    Removed,
    Changed,
    Restored,
}

/// <summary>
/// The changes that weaken the protection, with the reason. It looks at the direction: a longer retention is fine, a
/// shorter one is not. It only marks what the data shows, so an unknown field is never a risk.
/// </summary>
public static class RiskRules
{
    public static IReadOnlyList<string> Of(string kind, ChangeAction action, string? name, IReadOnlyList<FieldChange> fields, JsonObject? body)
    {
        var reasons = new List<string>();
        switch (action)
        {
            case ChangeAction.Removed when kind is ConfigCatalog.Jobs:
                reasons.Add("The job was deleted.");
                break;
            case ChangeAction.Removed when kind is ConfigCatalog.Repositories or ConfigCatalog.ScaleOutRepositories:
                reasons.Add("The repository was removed.");
                break;
            case ChangeAction.Removed when kind is ConfigCatalog.ProtectionGroups:
                reasons.Add("The protection group was deleted.");
                break;
            case ChangeAction.Added when kind is ConfigCatalog.GlobalExclusions:
                reasons.Add("No job backs up this machine any more.");
                break;
            case ChangeAction.Added when kind is ConfigCatalog.Users && ConfigDiff.Compare(null, body?["roles"]).Any(role => IsAdministrator(role.After)):
                reasons.Add("A new user or group is an administrator.");
                break;
            case ChangeAction.Changed:
                reasons.AddRange(fields.Select(field => Of(kind, field, fields)).OfType<string>());
                break;
        }

        return reasons.Distinct().ToList();
    }

    private static string? Of(string kind, FieldChange field, IReadOnlyList<FieldChange> all)
    {
        var path = field.Path;
        var turnedOff = field is { Operation: FieldOperation.Changed, Before: "true", After: "false" or null };
        var turnedOn = field is { Operation: FieldOperation.Changed, After: "true" };

        if (path == "isDisabled" && turnedOn)
            return kind == ConfigCatalog.ProtectionGroups ? "The protection group was disabled." : "The job was disabled.";
        if (Ends(path, "runAutomatically") && turnedOff)
            return "The job no longer runs on a schedule.";
        if (Has(path, "retentionPolicy") && Ends(path, "quantity") && Decreased(field)
            && !all.Any(other => Has(other.Path, "retentionPolicy") && Ends(other.Path, "type")))
            return $"The retention is shorter: {field.Before} to {field.After}.";
        if (Has(path, "gfsPolicy") && ((Ends(path, "isEnabled") && turnedOff) || (Has(path, "keepForNumberOf") && Decreased(field))))
            return "The long-term retention (GFS) was reduced.";
        if (Has(path, "immutab") && !Ends(path, "immutabilityMode") && (turnedOff || Decreased(field)))
            return "The immutability was reduced or turned off.";
        if (Has(path, "encrypt") && !Has(path, "encryptionDetection") && turnedOff)
            return "An encryption was turned off.";
        if (Ends(path, "mfaEnabled") && turnedOff)
            return "Multi-factor authentication was turned off.";

        return kind switch
        {
            ConfigCatalog.Jobs when field.Operation == FieldOperation.Removed && (Has(path, "includes") || Ends(path, "computers")) => "An object was taken out of the job.",
            ConfigCatalog.Jobs when field.Operation == FieldOperation.Added && Has(path, "excludes") => "An object was excluded from the job.",
            ConfigCatalog.ConfigurationBackup when path == "isEnabled" && turnedOff => "The configuration backup was turned off.",
            ConfigCatalog.Malware when Ends(path, "enabled") && turnedOff => "A malware detection was turned off.",
            ConfigCatalog.Analyzer when path == "dailyScanEnabled" && turnedOff => "The Security & Compliance Analyzer no longer runs every day.",
            ConfigCatalog.ScaleOutRepositories when path is "capacityTier.isEnabled" or "capacityTier.copyPolicyEnabled" && turnedOff => "The copy to the capacity tier was turned off.",
            ConfigCatalog.Users when field.Operation == FieldOperation.Added && path == "roles" && IsAdministrator(field.After) => "A user or group became an administrator.",
            ConfigCatalog.License when path == "status" && field.Before == "Valid" => "The license is no longer valid.",
            _ => null,
        };
    }

    private static bool Has(string path, string part) => path.Contains(part, StringComparison.OrdinalIgnoreCase);

    private static bool Ends(string path, string part) => path.EndsWith(part, StringComparison.OrdinalIgnoreCase);

    private static bool IsAdministrator(string? role) => role is not null && role.Contains("Administrator", StringComparison.OrdinalIgnoreCase);

    /// <summary>Also from a number to nothing.</summary>
    private static bool Decreased(FieldChange field) =>
        field.Operation == FieldOperation.Changed
        && decimal.TryParse(field.Before, NumberStyles.Float, CultureInfo.InvariantCulture, out var before)
        && (field.After is null || (decimal.TryParse(field.After, NumberStyles.Float, CultureInfo.InvariantCulture, out var after) && after < before));
}
