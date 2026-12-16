using System.Text.Json.Serialization;

namespace FocusManager.Persistence.Sqlite.Statistics;

/// <summary>
/// Local <c>StatisticsDocument</c> export of one device date (T104; <c>contracts/profile-data-model.schema.json</c>).
/// Field names and enum values follow the schema and <c>contracts/examples/profile-model/valid/statistics-daily-windows.json</c>.
/// This is a read-only local export: nothing here is uploaded or merged (T037).
/// </summary>
public sealed record StatisticsDailyDocument(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("documentKind")] string DocumentKind,
    [property: JsonPropertyName("bucketId")] string BucketId,
    [property: JsonPropertyName("date")] string Date,
    [property: JsonPropertyName("deviceId")] string DeviceId,
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("usage")] IReadOnlyList<UsageEntryDocument> Usage,
    [property: JsonPropertyName("sessions")] IReadOnlyList<SessionHistoryEntryDocument> Sessions,
    [property: JsonPropertyName("blockedAttempts")] IReadOnlyList<BlockedAttemptEntryDocument> BlockedAttempts,
    [property: JsonPropertyName("progress")] DailyProgressSummaryDocument Progress,
    [property: JsonPropertyName("sync")] SyncMetadataDocument Sync);

/// <summary><c>UsageEntry</c>: usage time of one application or website on the date.</summary>
public sealed record UsageEntryDocument(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("target")] string Target,
    [property: JsonPropertyName("durationSeconds")] long DurationSeconds);

/// <summary><c>SessionHistoryEntry</c>: one profile session completing on the date.</summary>
public sealed record SessionHistoryEntryDocument(
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("profileId")] string ProfileId,
    [property: JsonPropertyName("startedAtUtc")] string StartedAtUtc,
    [property: JsonPropertyName("endedAtUtc")] string EndedAtUtc,
    [property: JsonPropertyName("plannedDurationSeconds")] int? PlannedDurationSeconds,
    [property: JsonPropertyName("actualDurationSeconds")] int ActualDurationSeconds,
    [property: JsonPropertyName("completionStatus")] string CompletionStatus);

/// <summary><c>BlockedAttemptEntry</c>: blocked attempts to one target on the date.</summary>
public sealed record BlockedAttemptEntryDocument(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("target")] string Target,
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("lastAttemptAtUtc")] string LastAttemptAtUtc);

/// <summary><c>DailyProgressSummary</c>: the date's focused time and session counts.</summary>
public sealed record DailyProgressSummaryDocument(
    [property: JsonPropertyName("totalFocusedSeconds")] long TotalFocusedSeconds,
    [property: JsonPropertyName("completedSessionCount")] int CompletedSessionCount,
    [property: JsonPropertyName("endedEarlySessionCount")] int EndedEarlySessionCount);

/// <summary><c>SyncMetadata</c>: local revision metadata. Cross-device ordering is owned by T037.</summary>
public sealed record SyncMetadataDocument(
    [property: JsonPropertyName("revision")] long Revision,
    [property: JsonPropertyName("updatedAtUtc")] string UpdatedAtUtc,
    [property: JsonPropertyName("serverUpdatedAtUtc")] string? ServerUpdatedAtUtc,
    [property: JsonPropertyName("lastModifiedByDeviceId")] string LastModifiedByDeviceId,
    [property: JsonPropertyName("deleted")] bool Deleted,
    [property: JsonPropertyName("deletedAtUtc")] string? DeletedAtUtc);
