using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Storage;
using Latest = BaptisteTellier.Plugin.ConfigDrift.WebUi.Api.v_latest.Models;

namespace BaptisteTellier.Plugin.ConfigDrift.WebUi.Api;

internal static class EnumMap
{
    public static Latest.ChangeCategory ToDto(ChangeCategory value) => value switch
    {
        ChangeCategory.Job => Latest.ChangeCategory.Job,
        ChangeCategory.Server => Latest.ChangeCategory.Server,
        ChangeCategory.Restore => Latest.ChangeCategory.Restore,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static ChangeCategory ToDomain(Latest.ChangeCategory value) => value switch
    {
        Latest.ChangeCategory.Job => ChangeCategory.Job,
        Latest.ChangeCategory.Server => ChangeCategory.Server,
        Latest.ChangeCategory.Restore => ChangeCategory.Restore,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static Latest.ChangeAction ToDto(ChangeAction value) => value switch
    {
        ChangeAction.Added => Latest.ChangeAction.Added,
        ChangeAction.Removed => Latest.ChangeAction.Removed,
        ChangeAction.Changed => Latest.ChangeAction.Changed,
        ChangeAction.Restored => Latest.ChangeAction.Restored,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static Latest.ScanState ToDto(ScanState value) => value switch
    {
        ScanState.Queued => Latest.ScanState.Queued,
        ScanState.Running => Latest.ScanState.Running,
        ScanState.Completed => Latest.ScanState.Completed,
        ScanState.Failed => Latest.ScanState.Failed,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static List<Latest.FieldChange> ToDto(IEnumerable<FieldChange> fields) => fields.Select(field => new Latest.FieldChange(
        label: ConfigDiff.Label(field.Path),
        operation: field.Operation switch
        {
            FieldOperation.Changed => Latest.FieldOperation.Changed,
            FieldOperation.Added => Latest.FieldOperation.Added,
            FieldOperation.Removed => Latest.FieldOperation.Removed,
            _ => throw new ArgumentOutOfRangeException(nameof(fields), field.Operation, null),
        },
        before: field.Before,
        after: field.After)).ToList();
}
