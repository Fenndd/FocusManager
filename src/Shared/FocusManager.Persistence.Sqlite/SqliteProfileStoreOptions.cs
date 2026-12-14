namespace FocusManager.Persistence.Sqlite;

/// <summary>
/// Platform-supplied settings for <see cref="SqliteProfileStore"/>. Shared code has no platform
/// defaults: each agent host chooses the database location.
/// </summary>
public sealed record SqliteProfileStoreOptions
{
    /// <summary>
    /// Path of the SQLite database file. A relative path is resolved against the current directory
    /// when the store is created. A missing directory is created on first use.
    /// </summary>
    public required string DatabasePath { get; init; }
}
