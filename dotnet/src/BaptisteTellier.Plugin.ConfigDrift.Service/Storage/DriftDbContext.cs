using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Veeam.VSPC.Plugin.SDK.Data;

namespace BaptisteTellier.Plugin.ConfigDrift.Storage;

public sealed class DriftDbContext(DbContextOptions<DriftDbContext> options) : DbContext(options)
{
    public DbSet<ScanRecord> Scans => Set<ScanRecord>();

    public DbSet<KindState> Kinds => Set<KindState>();

    public DbSet<ObjectVersion> Versions => Set<ObjectVersion>();

    public DbSet<ChangeRecord> Changes => Set<ChangeRecord>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder) => builder.UseUtcTextDateTimeOffset();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<ScanRecord>(entity =>
        {
            entity.ToTable("Scans");
            entity.HasKey(scan => scan.Id);
            entity.Property(scan => scan.State).HasMaxLength(16).HasConversion(new ValueConverter<ScanState, string>(value => StoredNames.Of(value), stored => StoredNames.State(stored)));
            entity.Property(scan => scan.Error).HasMaxLength(1000);
            entity.HasIndex(scan => new { scan.ServerUid, scan.StartedAt });
            entity.HasIndex(scan => scan.StartedAt);
        });

        builder.Entity<KindState>(entity =>
        {
            entity.ToTable("Kinds");
            entity.HasKey(kind => new { kind.ServerUid, kind.Kind });
            entity.Property(kind => kind.Kind).HasMaxLength(64);
            entity.Property(kind => kind.Shape).HasMaxLength(32);
        });

        builder.Entity<ObjectVersion>(entity =>
        {
            entity.ToTable("Versions");
            entity.HasKey(version => version.Id);
            entity.Property(version => version.Kind).HasMaxLength(64);
            entity.Property(version => version.ObjectId).HasMaxLength(256);
            entity.Property(version => version.Name).HasMaxLength(512);
            entity.Property(version => version.Shape).HasMaxLength(32);
            entity.HasIndex(version => new { version.ServerUid, version.ValidTo });
            entity.HasIndex(version => version.ValidTo);
        });

        builder.Entity<ChangeRecord>(entity =>
        {
            entity.ToTable("Changes");
            entity.HasKey(change => change.Id);
            entity.Property(change => change.ServerName).HasMaxLength(256);
            entity.Property(change => change.CompanyName).HasMaxLength(256);
            entity.Property(change => change.Kind).HasMaxLength(64);
            entity.Property(change => change.ObjectName).HasMaxLength(512);
            entity.Property(change => change.InitiatedBy).HasMaxLength(256);
            entity.Property(change => change.Result).HasMaxLength(1000);
            entity.Property(change => change.AlarmId).HasMaxLength(128);
            entity.Property(change => change.ReviewedBy).HasMaxLength(256);
            entity.Property(change => change.ReviewComment).HasMaxLength(1000);
            entity.Property(change => change.Category).HasMaxLength(16).HasConversion(new ValueConverter<ChangeCategory, string>(value => StoredNames.Of(value), stored => StoredNames.Category(stored)));
            entity.Property(change => change.Action).HasMaxLength(16).HasConversion(new ValueConverter<ChangeAction, string>(value => StoredNames.Of(value), stored => StoredNames.Action(stored)));
            entity.HasIndex(change => change.OccurredAt);
            entity.HasIndex(change => new { change.ServerUid, change.OccurredAt });
            entity.HasIndex(change => change.AlarmId);
        });
    }
}

/// <summary>The stored names. They do not follow a renamed member, and an unknown one fails loudly.</summary>
public static class StoredNames
{
    public static string Of(ScanState value) => value switch
    {
        ScanState.Queued => "queued",
        ScanState.Running => "running",
        ScanState.Completed => "completed",
        ScanState.Failed => "failed",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static ScanState State(string stored) => stored switch
    {
        "queued" => ScanState.Queued,
        "running" => ScanState.Running,
        "completed" => ScanState.Completed,
        "failed" => ScanState.Failed,
        _ => throw new ArgumentOutOfRangeException(nameof(stored), stored, null),
    };

    public static string Of(ChangeCategory value) => value switch
    {
        ChangeCategory.Job => "job",
        ChangeCategory.Server => "server",
        ChangeCategory.Restore => "restore",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static ChangeCategory Category(string stored) => stored switch
    {
        "job" => ChangeCategory.Job,
        "server" => ChangeCategory.Server,
        "restore" => ChangeCategory.Restore,
        _ => throw new ArgumentOutOfRangeException(nameof(stored), stored, null),
    };

    public static string Of(ChangeAction value) => value switch
    {
        ChangeAction.Added => "added",
        ChangeAction.Removed => "removed",
        ChangeAction.Changed => "changed",
        ChangeAction.Restored => "restored",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static ChangeAction Action(string stored) => stored switch
    {
        "added" => ChangeAction.Added,
        "removed" => ChangeAction.Removed,
        "changed" => ChangeAction.Changed,
        "restored" => ChangeAction.Restored,
        _ => throw new ArgumentOutOfRangeException(nameof(stored), stored, null),
    };
}
