using System.Text.Json;
using FocusManager.Core.Models;
using Microsoft.Data.Sqlite;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests;

/// <summary>
/// Versioned profile storage (T029) on synthetic fixtures only: fresh files, databases of the
/// pre-profile test build, populated profile databases, and synthetic later schema versions. Each
/// <c>using</c> scope stands for one agent run; disposing the store releases the file as process exit
/// does.
/// </summary>
public sealed class SqliteProfileStoreTests
{
    // The shipped schema version; synthetic later steps start after it (T088 added version 2).
    private static readonly int Latest = SqliteProfileStoreMigrations.All.Count;

    // Tables created by schema versions 3 (T130), 4 (T098), 5 (T090) 6 (T104) and 8 (T151); only the allowance settings row has a default.
    private static readonly string[] DeviceLocalStateTables =
    [
        "active_sessions", "default_exception_overrides", "startup_selection",
        "emergency_exit_settings", "legacy_protection_limits", "emergency_exit_uses", "started_with_protection", "resumable_exit_waits",
        "trigger_launch_receipts", "trigger_limit_anchors", "trigger_limit_counters", "trigger_limit_coverage", "trigger_target_launch_counts", "trigger_target_usage",
        "statistics_blocked_attempts", "statistics_rest_calendar", "statistics_rest_history", "statistics_sessions", "statistics_state", "statistics_usage"
    ];

    private static bool IsSchemaOf(string snapshotLine, string table) =>
        snapshotLine.StartsWith($"table {table}:", StringComparison.Ordinal)
        || snapshotLine.StartsWith($"index sqlite_autoindex_{table}_", StringComparison.Ordinal)
        || snapshotLine.StartsWith($"index ix_{table}_", StringComparison.Ordinal);

    private static List<string> TableNames(TempDatabase database) =>
        database.Snapshot()
            .Where(line => line.StartsWith("table ", StringComparison.Ordinal))
            .Select(line => line["table ".Length..line.IndexOf(':')])
            .ToList();

    [Fact]
    public async Task FreshDatabase_HasNoProfiles_AcrossReopens()
    {
        using var database = new TempDatabase();

        using (var store = database.CreateProfileStore())
        {
            Assert.Empty(await store.ListProfilesAsync());
        }

        using (var store = database.CreateProfileStore())
        {
            Assert.Empty(await store.ListProfilesAsync());
            Assert.Null(await store.GetProfileAsync("study"));
        }

        Assert.Equal(Latest, database.UserVersion());

        // Only the profile, device-local state and statistics schemas exist: no seeded profile and no legacy whitelist tables.
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM profiles;"));
        Assert.Equal(
            [
                "active_sessions", "default_exception_overrides", "emergency_exit_settings", "emergency_exit_uses", "legacy_protection_limits", "profile_schedule_legacy_archive", "profiles", "resumable_exit_waits",
                "session_timers", "started_with_protection", "startup_selection",
                "statistics_blocked_attempts", "statistics_rest_calendar", "statistics_rest_history", "statistics_sessions", "statistics_state", "statistics_usage",
                "trigger_launch_receipts", "trigger_limit_anchors", "trigger_limit_counters", "trigger_limit_coverage", "trigger_target_launch_counts", "trigger_target_usage"
            ],
            TableNames(database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyTestBuildDatabase_YieldsNoProfiles_AndLeavesLegacyRowsUntouched(bool withAllowSubfolders)
    {
        using var database = new TempDatabase();
        database.Execute(withAllowSubfolders ? LegacySchemas.WithAllowSubfolders : LegacySchemas.WithoutAllowSubfolders);
        database.Execute(ProfileFixtures.LegacyTestBuildRows);
        var legacyBefore = database.Snapshot();

        using (var store = database.CreateProfileStore())
        {
            Assert.Empty(await store.ListProfilesAsync());
        }

        // Reopening neither imports the lists nor seeds a Study profile.
        using (var store = database.CreateProfileStore())
        {
            Assert.Empty(await store.ListProfilesAsync());
            Assert.Null(await store.GetProfileAsync("study"));
            Assert.Null(await store.GetProfileAsync("Study"));
        }

        var after = database.Snapshot();
        Assert.Equal(Latest, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM profiles;"));

        // The legacy tables, rows and study mode flag are exactly as before; only the empty profiles
        // table, the empty timer and device-local state tables and the version were added.
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM emergency_exit_settings;"));
        var legacyAfter = after
            .Where(line => !line.StartsWith("emergency_exit_settings row:", StringComparison.Ordinal))
            .Where(line => !line.StartsWith("user_version=", StringComparison.Ordinal))
            .Where(line => !line.StartsWith("table profiles:", StringComparison.Ordinal))
            .Where(line => !line.StartsWith("index sqlite_autoindex_profiles_", StringComparison.Ordinal))
            .Where(line => !line.StartsWith("table session_timers:", StringComparison.Ordinal))
            .Where(line => !line.StartsWith("index sqlite_autoindex_session_timers_", StringComparison.Ordinal))
            .Where(line => !IsSchemaOf(line, "profile_schedule_legacy_archive"))
            .Where(line => !DeviceLocalStateTables.Any(table => IsSchemaOf(line, table)))
            .ToList();
        Assert.Equal(legacyBefore.Skip(1), legacyAfter);
        Assert.Equal("user_version=0", legacyBefore[0]);
    }

    [Fact]
    public async Task ProfileNamesFromTheSharedVector_RoundTripWithoutNormalization()
    {
        using var suite = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "test-vectors", "profile-name-length.json")));
        var root = suite.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal("profile-name-length", root.GetProperty("suite").GetString());
        var names = root.GetProperty("cases").EnumerateArray()
            .Where(item => item.GetProperty("id").GetString() is "supplementary-at-contract-limit" or "combining-at-contract-limit")
            .Select(item => ProfileFixtures.Create(item.GetProperty("id").GetString()!,
                string.Concat(Enumerable.Repeat(item.GetProperty("unit").GetString()!, item.GetProperty("copies").GetInt32()))))
            .ToArray();
        Assert.Equal(2, names.Length);

        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            foreach (var profile in names)
            {
                await store.SaveProfileAsync(profile);
            }
        }

        using var reopened = database.CreateProfileStore();
        foreach (var expected in names)
        {
            Assert.Equal(expected, await reopened.GetProfileAsync(expected.ProfileId));
        }
    }

    [Fact]
    public async Task CreatedProfiles_KeepEntriesAndOptions_AcrossRestarts()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study", "allowlist", sortOrder: 1, revision: 3);
        var sleep = ProfileFixtures.Create("sleep", "Sleep", "blocklist", sortOrder: 0);
        var oldExam = ProfileFixtures.Create("old-exam", "Old Exam", sortOrder: 2, revision: 4, deleted: true);

        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(study);
            await store.SaveProfileAsync(sleep);
            await store.SaveProfileAsync(oldExam);
        }

        var populated = database.Snapshot();

        using (var store = database.CreateProfileStore())
        {
            Assert.Equal([sleep, study, oldExam], await store.ListProfilesAsync());
            Assert.Equal(study, await store.GetProfileAsync("study"));
            Assert.Equal(study.DocumentJson, (await store.GetProfileAsync("study"))!.DocumentJson);
        }

        // Reopening without writes changes nothing.
        Assert.Equal(populated, database.Snapshot());

        var renamed = ProfileFixtures.Create("study", "Study Renamed", "blocklist", sortOrder: 5, revision: 4);
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(renamed);
        }

        using (var store = database.CreateProfileStore())
        {
            Assert.Equal([sleep, oldExam, renamed], await store.ListProfilesAsync());
        }
    }

    [Fact]
    public async Task RepeatedOpensAndInitializations_DoNotChangeTheFile()
    {
        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        var hash = database.ComputeFileHash();

        for (var run = 0; run < 5; run++)
        {
            await using var store = database.CreateProfileStore();
            await store.InitializeAsync();
            await store.InitializeAsync();
            Assert.Single(await store.ListProfilesAsync());
        }

        Assert.Equal(hash, database.ComputeFileHash());
    }

    [Fact]
    public async Task ConcurrentFirstOpens_UpgradeOnce()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);

        var stores = Enumerable.Range(0, 4).Select(_ => database.CreateProfileStore()).ToList();
        try
        {
            await Task.WhenAll(stores.Select(store => store.InitializeAsync()));
        }
        finally
        {
            stores.ForEach(store => store.Dispose());
        }

        Assert.Equal(Latest, database.UserVersion());
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'profiles';"));
    }

    [Fact]
    public async Task FailedFirstMigration_LeavesLegacyFileUnchanged_AndLaterOpenSucceeds()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);
        database.Execute(ProfileFixtures.LegacyTestBuildRows);
        var before = database.Snapshot();
        var hash = database.ComputeFileHash();

        using (var store = database.CreateProfileStore(
            ProfileFixtures.Step(1, "CREATE TABLE profiles (profile_id TEXT PRIMARY KEY);", new IOException("Simulated failure"))))
        {
            await Assert.ThrowsAsync<IOException>(() => store.ListProfilesAsync());

            // The failed instance retries on the next call instead of assuming the schema exists.
            await Assert.ThrowsAsync<IOException>(() => store.ListProfilesAsync());
        }

        Assert.Equal(before, database.Snapshot());
        Assert.Equal(hash, database.ComputeFileHash());

        using (var store = database.CreateProfileStore())
        {
            Assert.Empty(await store.ListProfilesAsync());
        }

        Assert.Equal(Latest, database.UserVersion());
    }

    [Fact]
    public async Task FailedLaterMigration_RollsBackThatStep_AndKeepsProfiles()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study");
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(study);
        }

        var before = database.Snapshot();

        var failing = ProfileFixtures.Step(
            Latest + 1,
            "ALTER TABLE profiles ADD COLUMN last_used_at_utc TEXT; DELETE FROM profiles;",
            new InvalidOperationException("Simulated failure"));
        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(failing)))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.ListProfilesAsync());
        }

        Assert.Equal(before, database.Snapshot());

        // The current build still opens the database at version 1.
        using (var store = database.CreateProfileStore())
        {
            Assert.Equal([study], await store.ListProfilesAsync());
        }
    }

    [Fact]
    public async Task CancelledMigration_RollsBackThatStep()
    {
        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        var before = database.Snapshot();
        using var cancellation = new CancellationTokenSource();
        var interrupted = new SqliteProfileStoreMigration(Latest + 1, "Interrupted step", async (connection, transaction, cancellationToken) =>
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "CREATE TABLE profile_usage (profile_id TEXT NOT NULL);";
            await command.ExecuteNonQueryAsync(cancellationToken);

            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
        });

        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(interrupted)))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.InitializeAsync(cancellation.Token));
        }

        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task InterruptedMultiStepUpgrade_KeepsCompletedSteps_AndResumes()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);

        var step2 = ProfileFixtures.Step(Latest + 1, "CREATE TABLE profile_usage (profile_id TEXT NOT NULL);");
        var failingStep3 = ProfileFixtures.Step(Latest + 2, "CREATE TABLE profile_notes (note TEXT);", new IOException("Simulated failure"));
        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(step2, failingStep3)))
        {
            await Assert.ThrowsAsync<IOException>(() => store.InitializeAsync());
        }

        Assert.Equal(Latest + 1, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'profile_notes';"));

        var step3 = ProfileFixtures.Step(Latest + 2, "CREATE TABLE profile_notes (note TEXT);");
        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(step2, step3)))
        {
            Assert.Empty(await store.ListProfilesAsync());
        }

        Assert.Equal(Latest + 2, database.UserVersion());
    }

    [Fact]
    public async Task SupportedUpgrade_PreservesProfileRowsAndDocuments()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study", revision: 7);
        var sleep = ProfileFixtures.Create("sleep", "Sleep", "blocklist", sortOrder: 1);
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(study);
            await store.SaveProfileAsync(sleep);
        }

        var rowsBefore = database.Snapshot().Where(line => line.StartsWith("profiles row:", StringComparison.Ordinal)).ToList();

        var upgrade = ProfileFixtures.Step(Latest + 1, "ALTER TABLE profiles ADD COLUMN last_used_at_utc TEXT;");
        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(upgrade)))
        {
            Assert.Equal([study, sleep], await store.ListProfilesAsync());
        }

        Assert.Equal(Latest + 1, database.UserVersion());
        var rowsAfter = database.Snapshot()
            .Where(line => line.StartsWith("profiles row:", StringComparison.Ordinal))
            .Select(line => line[..line.LastIndexOf(" | ", StringComparison.Ordinal)])
            .ToList();
        Assert.Equal(rowsBefore, rowsAfter);

        // Saving after the upgrade keeps working and the data survives a further restart.
        var updated = ProfileFixtures.Create("study", "Study", revision: 8);
        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(upgrade)))
        {
            await store.SaveProfileAsync(updated);
        }

        using (var store = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(upgrade)))
        {
            Assert.Equal([updated, sleep], await store.ListProfilesAsync());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(96)]
    public async Task NewerSchemaVersion_IsRefused_WithoutChanges(int versionsAhead)
    {
        var version = Latest + versionsAhead;
        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        database.Execute($"PRAGMA user_version = {version};");
        var hash = database.ComputeFileHash();

        using (var store = database.CreateProfileStore())
        {
            var error = await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.ListProfilesAsync());
            Assert.Equal(version, error.DatabaseVersion);
            Assert.Equal(Latest, error.SupportedVersion);
            await Assert.ThrowsAsync<ProfileStoreVersionException>(
                () => store.SaveProfileAsync(ProfileFixtures.Create("sleep", "Sleep")));
        }

        Assert.Equal(hash, database.ComputeFileHash());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task NegativeSchemaVersion_IsRefused_WithoutChanges(int version)
    {
        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        database.Execute($"PRAGMA user_version = {version};");
        var hash = database.ComputeFileHash();

        using (var store = database.CreateProfileStore())
        {
            var error = await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.InitializeAsync());
            Assert.Equal(version, error.DatabaseVersion);
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.ListProfilesAsync());
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.GetProfileAsync("study"));
            await Assert.ThrowsAsync<ProfileStoreVersionException>(
                () => store.SaveProfileAsync(ProfileFixtures.Create("sleep", "Sleep")));
        }

        Assert.Equal(hash, database.ComputeFileHash());
    }

    [Fact]
    public async Task OpenOlderStore_CannotReadOrOverwrite_AfterNewerStoreUpgrades()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study");

        // The older build is already initialized and has written, as a running agent would have.
        await using var older = database.CreateProfileStore();
        await older.SaveProfileAsync(study);
        Assert.Equal([study], await older.ListProfilesAsync());

        var upgrade = ProfileFixtures.Step(Latest + 1, "ALTER TABLE profiles ADD COLUMN last_used_at_utc TEXT;");
        var newerStudy = ProfileFixtures.Create("study", "Study", revision: 2);
        await using (var newer = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(upgrade)))
        {
            await newer.SaveProfileAsync(newerStudy);
        }

        Assert.Equal(Latest + 1, database.UserVersion());

        // The older store keeps its pooled connection open, so compare contents rather than file bytes.
        var before = database.Snapshot();

        var stale = ProfileFixtures.Create("study", "Study Overwritten", revision: 9);
        var error = await Assert.ThrowsAsync<ProfileStoreVersionException>(() => older.SaveProfileAsync(stale));
        Assert.Equal(Latest + 1, error.DatabaseVersion);
        Assert.Equal(Latest, error.SupportedVersion);
        await Assert.ThrowsAsync<ProfileStoreVersionException>(
            () => older.SaveProfileAsync(ProfileFixtures.Create("sleep", "Sleep")));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => older.ListProfilesAsync());
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => older.GetProfileAsync("study"));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => older.InitializeAsync());

        Assert.Equal(before, database.Snapshot());

        await using (var newer = database.CreateProfileStore(ProfileFixtures.WithLaterSteps(upgrade)))
        {
            Assert.Equal([newerStudy], await newer.ListProfilesAsync());
        }
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(-1)]
    public async Task VersionChangedAfterInitialization_IsCheckedOnEveryOperation(int version)
    {
        using var database = new TempDatabase();
        await using var store = database.CreateProfileStore();
        await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        await store.InitializeAsync();

        database.Execute($"PRAGMA user_version = {version};");
        var before = database.Snapshot();

        await Assert.ThrowsAsync<ProfileStoreVersionException>(
            () => store.SaveProfileAsync(ProfileFixtures.Create("study", "Study Overwritten", revision: 2)));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.ListProfilesAsync());
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.GetProfileAsync("study"));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => store.InitializeAsync());

        Assert.Equal(before, database.Snapshot());

        // Once the version is supported again the same instance works without a restart.
        database.Execute($"PRAGMA user_version = {Latest};");
        Assert.Single(await store.ListProfilesAsync());
    }

    [Fact]
    public async Task UnexpectedProfilesTableAtVersionZero_IsNotOverwritten()
    {
        using var database = new TempDatabase();
        database.Execute("CREATE TABLE profiles (other TEXT); INSERT INTO profiles VALUES ('keep');");
        var before = database.Snapshot();

        using (var store = database.CreateProfileStore())
        {
            await Assert.ThrowsAsync<SqliteException>(() => store.InitializeAsync());
        }

        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task DamagedStoredDocument_IsReported_NotSkipped()
    {
        using var database = new TempDatabase();
        using (var store = database.CreateProfileStore())
        {
            await store.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        database.Execute("UPDATE profiles SET document_json = '{\"schemaVersion\": 1}';");

        using var reopened = database.CreateProfileStore();
        await Assert.ThrowsAsync<InvalidDataException>(() => reopened.ListProfilesAsync());
        await Assert.ThrowsAsync<InvalidDataException>(() => reopened.GetProfileAsync("study"));
    }

    [Fact]
    public async Task ProfileWhoseFieldsDisagreeWithItsDocument_IsRejected()
    {
        using var database = new TempDatabase();
        using var store = database.CreateProfileStore();
        var profile = ProfileFixtures.Create("study", "Study") with { Name = "Other" };

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveProfileAsync(profile));
        Assert.Empty(await store.ListProfilesAsync());
    }

    [Fact]
    public async Task LegacyStore_StillReadsItsListsAfterProfileUpgrade()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);
        database.Execute(ProfileFixtures.LegacyTestBuildRows);

        using (var profiles = database.CreateProfileStore())
        {
            await profiles.InitializeAsync();
        }

        using var legacy = database.CreateStore();
        var config = await legacy.LoadAsync();
        Assert.Equal([new AllowedApp("Word", @"C:\Synthetic\Office\WINWORD.EXE")], config.AllowedApps);
        Assert.Equal([new AllowedSite("Wikipedia", "wikipedia.org")], config.AllowedSites);
        Assert.Equal([new AllowedFolder("Study", @"C:\Synthetic\Study")], config.AllowedFolders);
    }

    [Fact]
    public void MigrationListWithGap_IsRejected()
    {
        using var database = new TempDatabase();

        Assert.Throws<ArgumentException>(() => database.CreateProfileStore(
            ProfileFixtures.WithLaterSteps(ProfileFixtures.Step(Latest + 2, "SELECT 1;"))));
    }
}
