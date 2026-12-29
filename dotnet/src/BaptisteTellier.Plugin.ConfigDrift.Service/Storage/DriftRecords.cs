using BaptisteTellier.Plugin.ConfigDrift.Scanning;

namespace BaptisteTellier.Plugin.ConfigDrift.Storage;

public enum ScanState
{
    Queued,
    Running,
    Completed,
    Failed,
}

public sealed class ScanRecord
{
    public required Guid Id { get; init; }
    public required Guid ServerUid { get; init; }
    public required bool Manual { get; init; }
    public required DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public ScanState State { get; set; }

    /// <summary>The first look at a server: it learns the configuration and reports nothing about it.</summary>
    public bool Baseline { get; set; }
    public int Changes { get; set; }
    public string Error { get; set; } = "";

    /// <summary>What this scan could not read, one line each.</summary>
    public string Notes { get; set; } = "";
}

/// <summary>How a kind was read the last time. Another shape means another meaning of the fields, so nothing is compared across it.</summary>
public sealed class KindState
{
    public required Guid ServerUid { get; init; }
    public required string Kind { get; init; }
    public required string Shape { get; set; }
    public required DateTimeOffset FirstReadAt { get; init; }
}

/// <summary>An object of the configuration from one time to another. The current one has no end. This is what makes two dates comparable.</summary>
public sealed class ObjectVersion
{
    public long Id { get; init; }
    public required Guid ServerUid { get; init; }
    public required string Kind { get; init; }
    public required string ObjectId { get; init; }
    public required string Name { get; init; }
    public required string Shape { get; init; }
    public required string Body { get; init; }
    public required DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset? ValidTo { get; set; }
}

/// <summary>One change of one object, or one restore.</summary>
public sealed class ChangeRecord
{
    /// <summary>For a restore, the id of its session: a later scan finds it again.</summary>
    public required Guid Id { get; init; }
    public required Guid ScanId { get; init; }
    public required Guid ServerUid { get; init; }
    public required string ServerName { get; init; }
    public required Guid CompanyUid { get; init; }
    public required string CompanyName { get; init; }

    /// <summary>When a scan found the change, or when the restore started.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The scan before, which did not have the change yet. Null for a restore, whose time is exact.</summary>
    public DateTimeOffset? NotBefore { get; init; }
    public required ChangeCategory Category { get; init; }
    public required ChangeAction Action { get; init; }
    public required string Kind { get; init; }
    public required string ObjectName { get; init; }
    public required bool Risky { get; init; }

    /// <summary>One reason a line.</summary>
    public string Reasons { get; init; } = "";

    /// <summary>The <see cref="FieldChange"/> list as JSON.</summary>
    public string Fields { get; init; } = "[]";
    public string InitiatedBy { get; init; } = "";
    public bool Finished { get; set; } = true;
    public string Result { get; set; } = "";
    public string AlarmId { get; set; } = "";
    public DateTimeOffset? ReviewedAt { get; set; }
    public string ReviewedBy { get; set; } = "";
    public string ReviewComment { get; set; } = "";
}
