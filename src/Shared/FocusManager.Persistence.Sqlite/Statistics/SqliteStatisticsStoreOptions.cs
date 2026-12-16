using System.Text.RegularExpressions;

namespace FocusManager.Persistence.Sqlite.Statistics;

/// <summary>
/// Platform-supplied settings for <see cref="SqliteStatisticsStore"/>. The database path is the same profile database
/// as <see cref="SqliteProfileStoreOptions"/>; the device identifier and platform label the local export only.
/// </summary>
public sealed partial record SqliteStatisticsStoreOptions
{
    /// <summary>Path of the SQLite database file (shared with the profile store; see <see cref="SqliteProfileStoreOptions"/>).</summary>
    public required string DatabasePath { get; init; }

    /// <summary>
    /// Opaque identifier of this device. Letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, starting with a letter or digit,
    /// at most 128 characters, so that <c>{date}_{deviceId}</c> is a valid bucket identifier.
    /// </summary>
    public required string DeviceId { get; init; }

    /// <summary>Platform label of the export: <c>windows</c>, <c>android</c> or <c>linux</c>.</summary>
    public required string Platform { get; init; }

    /// <summary>Clock used only to stamp the local export and writes. Tests inject a fixed clock.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    [GeneratedRegex("^[a-zA-Z0-9][a-zA-Z0-9._-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceIdPattern();

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(DatabasePath);
        ArgumentNullException.ThrowIfNull(Clock);
        if (!DeviceIdPattern().IsMatch(DeviceId ?? string.Empty))
        {
            throw new ArgumentException("The device identifier is not valid for an export bucket.", nameof(DeviceId));
        }

        if (Platform is not ("windows" or "android" or "linux"))
        {
            throw new ArgumentException("The platform must be windows, android or linux.", nameof(Platform));
        }
    }
}
