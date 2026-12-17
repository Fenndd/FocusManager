using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Profiles.Composition;
using FocusManager.Core.Profiles.Sessions;
using FocusManager.Core.Rules;
using FocusManager.Persistence.Sqlite.Profiles;
using Microsoft.Data.Sqlite;
using Xunit;

namespace FocusManager.Persistence.Sqlite.Tests.Profiles;

/// <summary>
/// Device-local session set storage (T130) on synthetic temp databases: sessions, Default Exceptions
/// overrides and the startup selection across restarts (a new store per simulated process), row
/// validation, and schema version 3 upgrades that keep T029 profile data and legacy rows.
/// </summary>
public sealed class SqliteDeviceLocalStateStoreTests
{
    private static readonly int LatestVersion = SqliteProfileStoreMigrations.All.Count;

    private static SqliteProfileStoreOptions Options(TempDatabase database) => new() { DatabasePath = database.DatabasePath };

    private static SqliteDeviceLocalStateStore OpenState(TempDatabase database) => new(Options(database));

    private static ActiveLocalSession Session(string id, string profileId, SessionTriggerKind trigger = SessionTriggerKind.Manual, DateTimeOffset? planned = null) => new()
    {
        SessionId = id,
        ProfileId = profileId,
        TriggerKind = trigger,
        StartedAtUtc = new DateTimeOffset(2026, 12, 15, 9, 30, 0, 123, TimeSpan.Zero).AddTicks(4567),
        PlannedEndAtUtc = planned
    };

    // ---- Fresh and legacy databases (N3) ---------------------------------------------------------------

    [Fact]
    public async Task FreshDatabase_HasNoSessionOverrideOrSelection_AndUsesTheLatestVersion()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);

        Assert.Empty(await state.LoadAllAsync());
        var overrides = await state.LoadOverridesAsync();
        Assert.Empty(overrides.Overrides);
        Assert.Empty(overrides.UnreadableEntryKeys);
        Assert.Equal(new StartupSelectionRecord(StartupSelectionStatus.Default, StartupProfileSelection.Default), await state.LoadSelectionAsync());

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM active_sessions;"));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM default_exception_overrides;"));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM startup_selection;"));
    }

    [Fact]
    public async Task LegacyTestBuildDatabase_OpensWithZeroSessionsOverridesAndTheDefaultSelection()
    {
        using var database = new TempDatabase();
        database.Execute(LegacySchemas.WithAllowSubfolders);
        database.Execute(ProfileFixtures.LegacyTestBuildRows);
        var legacyRows = RowLines(database, "settings", "allowed_apps", "allowed_folders", "allowed_sites");
        Assert.NotEmpty(legacyRows);

        await using (var state = OpenState(database))
        {
            Assert.Empty(await state.LoadAllAsync());
            Assert.Empty((await state.LoadOverridesAsync()).Overrides);
            Assert.Equal(StartupProfileSelection.Default, (await state.LoadSelectionAsync()).Selection);
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(legacyRows, RowLines(database, "settings", "allowed_apps", "allowed_folders", "allowed_sites"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM settings WHERE key = 'study_mode_enabled' AND value = '1';"));
        using var profiles = database.CreateProfileStore();
        Assert.Empty(await profiles.ListProfilesAsync());
    }

    // ---- Sessions --------------------------------------------------------------------------------------

    [Fact]
    public async Task Session_RoundTripsExactly_AcrossStoreInstances()
    {
        using var database = new TempDatabase();
        var planned = new DateTimeOffset(2026, 12, 15, 11, 0, 0, TimeSpan.Zero).AddTicks(99);
        var open = Session("s-open", "study");
        var timed = Session("s-timed", "sleep", SessionTriggerKind.AutoStart, planned);

        await using (var state = OpenState(database))
        {
            Assert.Equal(StoredSessionAddStatus.Added, (await state.TryAddAsync(open)).Status);
            Assert.Equal(StoredSessionAddStatus.Added, (await state.TryAddAsync(timed)).Status);
        }

        await using (var state = OpenState(database))
        {
            var rows = await state.LoadAllAsync();
            Assert.Equal(
                [
                    new ActiveSessionRecord("s-open", ActiveSessionRecordStatus.Valid, open),
                    new ActiveSessionRecord("s-timed", ActiveSessionRecordStatus.Valid, timed)
                ],
                rows);
            Assert.Equal(planned, rows[1].Session!.PlannedEndAtUtc);
        }
    }

    [Fact]
    public async Task ProfileWithAStoredSession_IsNotAddedAgain_AndReportsTheExistingSession()
    {
        using var database = new TempDatabase();
        var first = Session("s1", "study");
        await using var state = OpenState(database);
        await state.TryAddAsync(first);

        var again = await state.TryAddAsync(Session("s2", "study", SessionTriggerKind.AutoStart));

        Assert.Equal(StoredSessionAddStatus.ProfileAlreadyActive, again.Status);
        Assert.Equal(first, again.Existing);
        Assert.Equal(["s1"], (await state.LoadAllAsync()).Select(x => x.SessionId));
    }

    [Fact]
    public async Task ConcurrentStartsOfOneProfile_AddExactlyOneSession()
    {
        using var database = new TempDatabase();
        await using (var warm = OpenState(database))
        {
            await warm.LoadAllAsync();
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async i =>
        {
            await using var state = OpenState(database);
            return await state.TryAddAsync(Session($"s{i}", "study"));
        }));

        Assert.Single(results, x => x.Status == StoredSessionAddStatus.Added);
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM active_sessions;"));
    }

    [Fact]
    public async Task RemoveAsync_RemovesOnlyThatSession()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);
        await state.TryAddAsync(Session("s1", "study"));
        await state.TryAddAsync(Session("s2", "sleep"));

        Assert.True(await state.RemoveAsync("s1"));
        Assert.False(await state.RemoveAsync("s1"));
        Assert.Equal(["s2"], (await state.LoadAllAsync()).Select(x => x.SessionId));
    }

    [Fact]
    public async Task InvalidSession_IsNotStored()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);

        await Assert.ThrowsAsync<ArgumentException>(() => state.TryAddAsync(Session("", "study")));
        await Assert.ThrowsAsync<ArgumentException>(() => state.TryAddAsync(Session("s1", "")));
        await Assert.ThrowsAsync<ArgumentException>(() => state.TryAddAsync(Session("s1", new string('p', 129))));
        await Assert.ThrowsAsync<ArgumentException>(() => state.TryAddAsync(
            Session("s1", "study", planned: new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero))));
        Assert.Empty(await state.LoadAllAsync());
    }

    [Theory]
    [InlineData("trigger_kind = 'Manual'")]
    [InlineData("trigger_kind = 'bogus'")]
    [InlineData("profile_id = ''")]
    [InlineData("profile_id = x'00'")]
    [InlineData("started_at_utc_ticks = 'abc'")]
    [InlineData("started_at_utc_ticks = -1")]
    [InlineData("started_at_utc_ticks = 9223372036854775807")]
    [InlineData("planned_end_at_utc_ticks = 'later'")]
    [InlineData("planned_end_at_utc_ticks = 1")]
    [InlineData("state_version = 0")]
    [InlineData("state_version = 'one'")]
    public async Task CorruptRow_IsReportedAndKept_WhileOtherSessionsContinue(string damage)
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.TryAddAsync(Session("damaged", "study"));
            await state.TryAddAsync(Session("healthy", "sleep"));
        }

        database.Execute($"UPDATE active_sessions SET {damage} WHERE session_id = 'damaged';");
        var damagedRow = Row(database, "active_sessions", "damaged");

        await using (var state = OpenState(database))
        {
            var rows = await state.LoadAllAsync();
            Assert.Equal(ActiveSessionRecordStatus.Corrupt, rows.Single(x => x.SessionId == "damaged").Status);
            Assert.Null(rows.Single(x => x.SessionId == "damaged").Session);
            Assert.Equal(ActiveSessionRecordStatus.Valid, rows.Single(x => x.SessionId == "healthy").Status);
        }

        Assert.Equal(damagedRow, Row(database, "active_sessions", "damaged"));
    }

    [Fact]
    public async Task NewerRowVersion_IsReportedAndKept_AndBlocksANewSessionForItsProfile()
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.TryAddAsync(Session("future", "study"));
        }

        database.Execute("UPDATE active_sessions SET state_version = 2, trigger_kind = 'future-kind' WHERE session_id = 'future';");
        var row = Row(database, "active_sessions", "future");

        await using (var state = OpenState(database))
        {
            Assert.Equal(ActiveSessionRecordStatus.UnsupportedVersion, (await state.LoadAllAsync()).Single().Status);
            var added = await state.TryAddAsync(Session("s2", "study"));
            Assert.Equal(StoredSessionAddStatus.ProfileAlreadyActive, added.Status);
            Assert.Null(added.Existing);
        }

        Assert.Equal(row, Row(database, "active_sessions", "future"));
        await using (var state = OpenState(database))
        {
            Assert.True(await state.RemoveAsync("future"));
        }
    }

    [Fact]
    public async Task LastUsed_FollowsManualMutationsAcrossSeparateHandles_WithoutChangingSelectionSettings()
    {
        using var database = new TempDatabase();
        await using var first = OpenState(database);
        await using var second = OpenState(database);
        var prefs = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["explicit"]
        };
        await first.SaveAsync(prefs);

        await Task.WhenAll(
            first.TryAddAsync(Session("s1", "study")),
            second.TryAddAsync(Session("s2", "sleep")));
        await first.TryAddAsync(Session("a1", "work", SessionTriggerKind.AutoStart));
        var already = await second.TryAddAsync(Session("s3", "work"));

        Assert.Equal(StoredSessionAddStatus.ProfileAlreadyActive, already.Status);
        Assert.Equal(prefs with { LastUsedProfileIds = ["study", "sleep"] }, (await second.LoadSelectionAsync()).Selection);

        Assert.True(await first.RemoveAsync("s1"));
        Assert.True(await second.RemoveAsync("a1"));
        await using var reopened = OpenState(database);
        Assert.Equal(prefs with { LastUsedProfileIds = ["sleep"] }, (await reopened.LoadSelectionAsync()).Selection);
        Assert.True(await reopened.RemoveAsync("s2"));
        Assert.Equal(prefs, (await first.LoadSelectionAsync()).Selection);
    }

    [Fact]
    public async Task FailedLastUsedWrite_RollsBackTheManualSessionInsertAndRemoval()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);
        await state.TryAddAsync(Session("s1", "study"));
        database.Execute("""
            CREATE TRIGGER reject_test_startup_write BEFORE UPDATE ON startup_selection
            BEGIN
                SELECT RAISE(ABORT, 'synthetic write failure');
            END;
            """);

        await Assert.ThrowsAsync<SqliteException>(() => state.TryAddAsync(Session("s2", "sleep")));
        await Assert.ThrowsAsync<SqliteException>(() => state.RemoveAsync("s1"));

        Assert.Equal(["s1"], (await state.LoadAllAsync()).Select(x => x.SessionId));
        Assert.Equal(["study"], (await state.LoadSelectionAsync()).Selection.LastUsedProfileIds);
        Assert.Equal(StoredSessionAddStatus.Added,
            (await state.TryAddAsync(Session("a1", "work", SessionTriggerKind.AutoStart))).Status);
        Assert.Equal(["study"], (await state.LoadSelectionAsync()).Selection.LastUsedProfileIds);
    }

    // ---- Default Exceptions overrides ------------------------------------------------------------------

    [Fact]
    public async Task Override_PersistsAcrossRestart_AndClearRestoresTheDefault()
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.SetEnabledAsync("calculator", false);
            await state.SetEnabledAsync("clock", false);
            await state.SetEnabledAsync("clock", true);
        }

        await using (var state = OpenState(database))
        {
            var loaded = await state.LoadOverridesAsync();
            Assert.Equal(
                [new DefaultExceptionOverride("calculator", false), new DefaultExceptionOverride("clock", true)],
                loaded.Overrides);
            Assert.Empty(loaded.UnreadableEntryKeys);
            Assert.False(loaded.IsEnabled("calculator"));
            Assert.True(loaded.IsEnabled("clock"));
            Assert.True(loaded.IsEnabled("file-explorer"));
            Assert.Equal(["file-explorer", "clock"], loaded.EnabledKeys(["file-explorer", "calculator", "clock"]));

            Assert.True(await state.ClearAsync("calculator"));
            Assert.False(await state.ClearAsync("calculator"));
        }

        await using (var state = OpenState(database))
        {
            var loaded = await state.LoadOverridesAsync();
            Assert.True(loaded.IsEnabled("calculator"));
            Assert.Equal(["clock"], loaded.Overrides.Select(x => x.EntryKey));
        }
    }

    [Fact]
    public async Task FixedExplorer_CannotBeOverridden_AndLegacyRemovalIsIgnoredWithoutChangingTheRow()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);
        var explorer = DefaultExceptionEntryKeys.WindowsFileExplorer;
        await state.LoadOverridesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => state.SetEnabledAsync(explorer, false));
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM default_exception_overrides;"));

        database.Execute("INSERT INTO default_exception_overrides VALUES ('file-explorer', 1, 0);");
        var legacy = Row(database, "default_exception_overrides", explorer);
        await Assert.ThrowsAsync<ArgumentException>(() => state.SetEnabledAsync(explorer, false));
        await Assert.ThrowsAsync<ArgumentException>(() => state.SetEnabledAsync(explorer, true));
        await state.SetEnabledAsync("clock", false);
        await state.SetEnabledAsync("calculator", false);

        await using var reopened = OpenState(database);
        var effective = await reopened.LoadOverridesAsync();
        Assert.Equal(["calculator", "clock"], effective.Overrides.Select(x => x.EntryKey));
        Assert.Equal([explorer], effective.EnabledKeys([explorer, "clock", "calculator"]));
        Assert.Equal(legacy, Row(database, "default_exception_overrides", explorer));
    }

    [Fact]
    public async Task Override_IsKeptWhileTheResolverDoesNotReturnTheEntry()
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.SetEnabledAsync("calculator", false);
        }

        await using (var state = OpenState(database))
        {
            // A resolver pass without the entry neither reads nor drops the stored override.
            Assert.Equal(["file-explorer"], (await state.LoadOverridesAsync()).EnabledKeys(["file-explorer"]));
            Assert.Equal(["calculator"], (await state.LoadOverridesAsync()).Overrides.Select(x => x.EntryKey));
            Assert.Empty((await state.LoadOverridesAsync()).EnabledKeys(["calculator"]));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" calculator")]
    public async Task InvalidOverrideKey_IsNotStored(string key)
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);

        await Assert.ThrowsAsync<ArgumentException>(() => state.SetEnabledAsync(key, false));
        Assert.Empty((await state.LoadOverridesAsync()).Overrides);
    }

    [Theory]
    [InlineData("enabled = 2")]
    [InlineData("enabled = 'no'")]
    [InlineData("state_version = 2")]
    [InlineData("state_version = 0")]
    public async Task UnreadableOverrideRow_IsReportedAndKept_AndTheEntryHasItsDefault(string damage)
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.SetEnabledAsync("calculator", false);
            await state.SetEnabledAsync("clock", false);
        }

        database.Execute($"UPDATE default_exception_overrides SET {damage} WHERE entry_key = 'calculator';");
        var row = Row(database, "default_exception_overrides", "calculator");

        await using (var state = OpenState(database))
        {
            var loaded = await state.LoadOverridesAsync();
            Assert.Equal(["calculator"], loaded.UnreadableEntryKeys);
            Assert.Equal([new DefaultExceptionOverride("clock", false)], loaded.Overrides);
            Assert.True(loaded.IsEnabled("calculator"));
        }

        Assert.Equal(row, Row(database, "default_exception_overrides", "calculator"));
    }

    // ---- Startup selection -----------------------------------------------------------------------------

    [Fact]
    public async Task LegacyPartialLastUsed_ProjectsBothManualSessionsOnReadWithoutChangingStorage()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);
        await state.TryAddAsync(Session("s1", "study"));
        await state.TryAddAsync(Session("s2", "sleep"));
        await state.TryAddAsync(Session("a1", "work", SessionTriggerKind.AutoStart));
        var oldSelection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            LastUsedProfileIds = ["sleep"]
        };
        await state.SaveAsync(oldSelection);
        var before = RowLines(database, "startup_selection", "active_sessions");

        await using var reopened = OpenState(database);
        var actual = await reopened.LoadSelectionAsync();

        Assert.Equal(oldSelection with { LastUsedProfileIds = ["study", "sleep"] }, actual.Selection);
        Assert.Equal(before, RowLines(database, "startup_selection", "active_sessions"));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("automatic")]
    [InlineData("unreadable-manual")]
    public async Task LegacyLastUsedWithoutReadableManualSessions_NeverRestartsAnEndedProfile(string scenario)
    {
        using var database = new TempDatabase();
        using var profiles = database.CreateProfileStore();
        await profiles.SaveProfileAsync(ProfileFixtures.Create("ended", "Ended"));
        await profiles.SaveProfileAsync(ProfileFixtures.Create("explicit", "Explicit", sortOrder: 1));
        var oldSelection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.LastUsed,
            ExplicitProfileIds = ["explicit"],
            LastUsedProfileIds = ["ended"]
        };

        await using (var state = OpenState(database))
        {
            if (scenario == "automatic")
            {
                await state.TryAddAsync(Session("automatic", "explicit", SessionTriggerKind.AutoStart));
            }
            else if (scenario == "unreadable-manual")
            {
                await state.TryAddAsync(Session("unreadable", "explicit"));
                database.Execute("UPDATE active_sessions SET started_at_utc_ticks = -1 WHERE session_id = 'unreadable';");
                Assert.Equal(ActiveSessionRecordStatus.Corrupt, Assert.Single(await state.LoadAllAsync()).Status);
            }

            await state.SaveAsync(oldSelection);
        }

        var before = RowLines(database, "startup_selection", "active_sessions");
        Assert.Contains(before, row => row.StartsWith("startup_selection row:", StringComparison.Ordinal)
            && row.Contains("""["ended"]""", StringComparison.Ordinal));
        await using var reopened = OpenState(database);
        Assert.Equal(new StartupSelectionRecord(StartupSelectionStatus.Valid, oldSelection with { LastUsedProfileIds = [] }),
            await reopened.LoadSelectionAsync());

        var startup = await new ActiveSessionService(profiles, reopened, reopened).StartFromStartupSelectionAsync();
        Assert.Equal(StartupResolutionReason.Selected, startup.Resolution.Reason);
        Assert.Empty(startup.Resolution.ProfileIdsToStart);
        Assert.Empty(startup.Starts);
        Assert.Equal(before, RowLines(database, "startup_selection", "active_sessions"));
    }

    [Fact]
    public async Task Selection_RoundTripsAcrossRestart()
    {
        using var database = new TempDatabase();
        var selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["study", "sleep"],
            LastUsedProfileIds = ["work"]
        };

        await using (var state = OpenState(database))
        {
            await state.SaveAsync(selection);
        }

        var raw = Row(database, "startup_selection", "1");
        await using (var state = OpenState(database))
        {
            Assert.Equal(new StartupSelectionRecord(StartupSelectionStatus.Valid, selection with { LastUsedProfileIds = [] }),
                await state.LoadSelectionAsync());
        }

        Assert.Equal(raw, Row(database, "startup_selection", "1"));
    }

    [Fact]
    public async Task SetLastUsed_ReplacesOnlyTheRawLastUsedList_NotTheEffectiveProjection()
    {
        using var database = new TempDatabase();
        var selection = new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["study"],
            LastUsedProfileIds = ["old"]
        };

        await using var state = OpenState(database);
        await state.SetLastUsedAsync(["first"]);
        Assert.Equal(StartupProfileSelection.Default, (await state.LoadSelectionAsync()).Selection);
        Assert.Equal(1, database.QueryLong(
            "SELECT count(*) FROM startup_selection WHERE last_used_profile_ids = json_array('first');"));

        await state.SaveAsync(selection);
        await state.SetLastUsedAsync(["sleep", "work"]);

        Assert.Equal(selection with { LastUsedProfileIds = [] }, (await state.LoadSelectionAsync()).Selection);
        Assert.Equal(1, database.QueryLong(
            "SELECT count(*) FROM startup_selection WHERE last_used_profile_ids = json_array('sleep', 'work');"));
    }

    [Fact]
    public async Task InvalidSelection_IsNotStored()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);

        await Assert.ThrowsAsync<ArgumentException>(() => state.SaveAsync(new StartupProfileSelection { ExplicitProfileIds = ["a", "a"] }));
        await Assert.ThrowsAsync<ArgumentException>(() => state.SaveAsync(new StartupProfileSelection { LastUsedProfileIds = [""] }));
        await Assert.ThrowsAsync<ArgumentException>(() => state.SetLastUsedAsync(["a", "a"]));
        Assert.Equal(StartupSelectionStatus.Default, (await state.LoadSelectionAsync()).Status);
    }

    [Theory]
    [InlineData("auto_start_on_launch = 2")]
    [InlineData("selection_mode = 'sometimes'")]
    [InlineData("explicit_profile_ids = 'not json'")]
    [InlineData("explicit_profile_ids = '[1]'")]
    [InlineData("last_used_profile_ids = '[\"a\",\"a\"]'")]
    [InlineData("last_used_profile_ids = 'null'")]
    [InlineData("state_version = 0")]
    public async Task CorruptSelectionRow_ReadsAsDefaultOff_AndIsKeptThroughLastUsedUpdatesAndManualStarts(string damage)
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.SaveAsync(new StartupProfileSelection { AutoStartBlockingOnLaunch = true });
        }

        database.Execute($"UPDATE startup_selection SET {damage};");
        var row = Row(database, "startup_selection", "1");

        await using (var state = OpenState(database))
        {
            var record = await state.LoadSelectionAsync();
            Assert.Equal(StartupSelectionStatus.Corrupt, record.Status);
            Assert.False(record.Selection.AutoStartBlockingOnLaunch);
            Assert.Equal(row, Row(database, "startup_selection", "1"));

            await state.SetLastUsedAsync(["study"]);
            Assert.Equal(StartupSelectionStatus.Corrupt, (await state.LoadSelectionAsync()).Status);
            Assert.Equal(row, Row(database, "startup_selection", "1"));

            // A manual start records last-used through the same call and also leaves the row alone.
            using var profiles = database.CreateProfileStore();
            await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
            var service = new ActiveSessionService(profiles, state, state);
            Assert.Equal(SessionStartStatus.Started, (await service.StartAsync("study", SessionTriggerKind.Manual)).Status);
            Assert.Equal(StartupSelectionStatus.Corrupt, (await state.LoadSelectionAsync()).Status);
            Assert.Equal(row, Row(database, "startup_selection", "1"));

            // Only an explicit save replaces it.
            await state.SaveAsync(StartupProfileSelection.Default);
            Assert.Equal(StartupSelectionStatus.Valid, (await state.LoadSelectionAsync()).Status);
        }
    }

    [Fact]
    public async Task NewerSelectionRow_ReadsAsDefaultOff_AndIsNotOverwrittenByLastUsedUpdates()
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.SaveAsync(new StartupProfileSelection { AutoStartBlockingOnLaunch = true });
        }

        database.Execute("UPDATE startup_selection SET state_version = 2, selection_mode = 'future-mode';");
        var row = Row(database, "startup_selection", "1");

        await using (var state = OpenState(database))
        {
            var record = await state.LoadSelectionAsync();
            Assert.Equal(StartupSelectionStatus.UnsupportedVersion, record.Status);
            Assert.False(record.Selection.AutoStartBlockingOnLaunch);

            await state.SetLastUsedAsync(["study"]);
            Assert.Equal(row, Row(database, "startup_selection", "1"));

            // An explicit save by the user does replace it.
            await state.SaveAsync(StartupProfileSelection.Default);
            Assert.Equal(StartupSelectionStatus.Valid, (await state.LoadSelectionAsync()).Status);
        }
    }

    // ---- Shared session set over SQLite (acceptance criteria 1, 2 and 4) -------------------------------

    [Fact]
    public async Task SessionSet_EndingOneOfTwoSessions_LeavesTheRemainingProfile_AcrossRestart()
    {
        using var database = new TempDatabase();
        var evaluator = new ProfileCompositionEvaluator(PathRules.Windows);
        string studySession;
        string sleepSession;

        using (var profiles = database.CreateProfileStore())
        await using (var state = OpenState(database))
        {
            await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study", "allowlist"));
            await profiles.SaveProfileAsync(ProfileFixtures.Create("sleep", "Sleep", "blocklist", sortOrder: 1));
            var service = new ActiveSessionService(profiles, state, state);

            var started = await service.StartAsync(["study", "sleep"], SessionTriggerKind.Manual);
            studySession = started[0].Session!.SessionId;
            sleepSession = started[1].Session!.SessionId;

            var both = (await service.GetActiveProfileRulesAsync(ProfilePlatform.Windows)).Profiles;
            Assert.False(evaluator.EvaluateSiteOpen("other.example.test", both).IsAllowed);
            Assert.False(evaluator.EvaluateSiteOpen("docs.example.test", both).IsAllowed);

            await service.EndSessionAsync(studySession);
            var remaining = (await service.GetActiveProfileRulesAsync(ProfilePlatform.Windows)).Profiles;
            Assert.Equal(["sleep"], remaining.Select(x => x.ProfileId));
            Assert.True(evaluator.EvaluateSiteOpen("other.example.test", remaining).IsAllowed);
            Assert.False(evaluator.EvaluateSiteOpen("docs.example.test", remaining).IsAllowed);
        }

        using (var profiles = database.CreateProfileStore())
        await using (var state = OpenState(database))
        {
            var service = new ActiveSessionService(profiles, state, state);

            var sessions = await service.ListSessionsAsync();
            Assert.Equal(sleepSession, sessions.Single().SessionId);
            Assert.Equal(["sleep"], await service.GetActiveProfileIdsAsync());
            var rules = (await service.GetActiveProfileRulesAsync(ProfilePlatform.Windows)).Profiles;
            Assert.True(evaluator.EvaluateSiteOpen("other.example.test", rules).IsAllowed);
        }
    }

    [Fact]
    public async Task SessionSet_RejectsMissingAndTombstonedProfiles_AndGuardsActiveProfileEdits()
    {
        using var database = new TempDatabase();
        using var profiles = database.CreateProfileStore();
        await using var state = OpenState(database);
        await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        await profiles.SaveProfileAsync(ProfileFixtures.Create("old", "Old", deleted: true, sortOrder: 1));
        var service = new ActiveSessionService(profiles, state, state);

        Assert.Equal(SessionStartStatus.ProfileNotFound, (await service.StartAsync("missing", SessionTriggerKind.Manual)).Status);
        Assert.Equal(SessionStartStatus.ProfileDeleted, (await service.StartAsync("old", SessionTriggerKind.Manual)).Status);
        Assert.Empty(await service.ListSessionsAsync());

        var started = await service.StartAsync("study", SessionTriggerKind.Manual);
        var edit = ProfileFixtures.Create("study", "Renamed", revision: 2);

        Assert.Equal(ProfileWriteStatus.RejectedActiveProfile, (await service.SaveProfileAsync(edit)).Status);
        Assert.Equal("Study", (await profiles.GetProfileAsync("study"))!.Name);

        await service.EndSessionAsync(started.Session!.SessionId);
        Assert.True((await service.SaveProfileAsync(edit)).IsSaved);
        Assert.Equal("Renamed", (await profiles.GetProfileAsync("study"))!.Name);
    }

    [Fact]
    public async Task StartupSelection_AfterTwoManualStartsAndRestart_ObservesTheRemainingLastUsedProfile()
    {
        using var database = new TempDatabase();
        using (var profiles = database.CreateProfileStore())
        await using (var state = OpenState(database))
        {
            await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
            await profiles.SaveProfileAsync(ProfileFixtures.Create("sleep", "Sleep", "blocklist", sortOrder: 1));
            var service = new ActiveSessionService(profiles, state, state);

            var first = await service.StartAsync("study", SessionTriggerKind.Manual);
            await service.StartAsync("sleep", SessionTriggerKind.Manual);
            Assert.Equal(2, (await state.LoadSelectionAsync()).Selection.LastUsedProfileIds.Count);
            await service.EndSessionAsync(first.Session!.SessionId);

            // Off by default: launching starts nothing.
            Assert.Empty((await service.StartFromStartupSelectionAsync()).Starts);
            await state.SaveAsync((await state.LoadSelectionAsync()).Selection with { AutoStartBlockingOnLaunch = true });
        }

        using (var profiles = database.CreateProfileStore())
        await using (var state = OpenState(database))
        {
            var service = new ActiveSessionService(profiles, state, state);
            var result = await service.StartFromStartupSelectionAsync();

            Assert.Equal(["sleep"], result.Resolution.ProfileIdsToStart);
            Assert.Equal(SessionStartStatus.AlreadyActive, Assert.Single(result.Starts).Status);
            Assert.Equal(SessionTriggerKind.Manual, (await service.ListSessionsAsync()).Single().TriggerKind);
            Assert.Equal(["sleep"], (await state.LoadSelectionAsync()).Selection.LastUsedProfileIds);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LastUsed_AnEndThroughAnotherHandleBetweenReads_DoesNotStartTheProfile(bool combinedStores)
    {
        using var database = new TempDatabase();
        using var profiles = database.CreateProfileStore();
        await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        await using var startupState = OpenState(database);
        await using var endingState = OpenState(database);
        var endingService = new ActiveSessionService(profiles, endingState, endingState);
        var manual = await endingService.StartAsync("study", SessionTriggerKind.Manual);
        await startupState.SaveAsync((await startupState.LoadSelectionAsync()).Selection with
        {
            AutoStartBlockingOnLaunch = true
        });

        var barrier = new ProfileListBarrier(profiles);
        var startupService = new ActiveSessionService(barrier, startupState, combinedStores ? startupState : endingState);
        var startup = startupService.StartFromStartupSelectionAsync();
        try
        {
            // Startup has read the manual profile selection but has not reached its per-profile action.
            await barrier.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(SessionEndStatus.Ended, (await endingService.EndSessionAsync(manual.Session!.SessionId)).Status);
        }
        finally
        {
            barrier.Resume.SetResult();
        }

        var lastUsed = await startup.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(["study"], lastUsed.Resolution.ProfileIdsToStart);
        Assert.Empty(lastUsed.Starts);
        Assert.Empty(await startupState.LoadAllAsync());
        Assert.Empty((await startupState.LoadSelectionAsync()).Selection.LastUsedProfileIds);

        // Explicit startup is distinct: a configured profile can still be started when no session exists.
        await startupState.SaveAsync(new StartupProfileSelection
        {
            AutoStartBlockingOnLaunch = true,
            SelectionMode = StartupSelectionMode.Explicit,
            ExplicitProfileIds = ["study"]
        });
        var explicitService = new ActiveSessionService(profiles, startupState, startupState);
        var explicitStartup = await explicitService.StartFromStartupSelectionAsync();

        Assert.Equal(SessionStartStatus.Started, Assert.Single(explicitStartup.Starts).Status);
        var active = Assert.Single(await startupState.LoadAllAsync()).Session!;
        Assert.Equal(SessionTriggerKind.AutoStart, active.TriggerKind);
        Assert.NotEqual(manual.Session!.SessionId, active.SessionId);
        Assert.Empty((await startupState.LoadSelectionAsync()).Selection.LastUsedProfileIds);
    }

    private sealed class ProfileListBarrier(IProfileStore inner) : IProfileStore
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<IReadOnlyList<StoredProfile>> ListProfilesAsync(CancellationToken cancellationToken = default)
        {
            Entered.SetResult();
            await Resume.Task.WaitAsync(cancellationToken);
            return await inner.ListProfilesAsync(cancellationToken);
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) =>
            inner.InitializeAsync(cancellationToken);

        public Task<StoredProfile?> GetProfileAsync(string profileId, CancellationToken cancellationToken = default) =>
            inner.GetProfileAsync(profileId, cancellationToken);

        public Task SaveProfileAsync(StoredProfile profile, CancellationToken cancellationToken = default) =>
            inner.SaveProfileAsync(profile, cancellationToken);
    }

    // ---- Migrations (version 3) ------------------------------------------------------------------------

    [Fact]
    public async Task VersionTwoDatabase_UpgradesAndKeepsProfilesAndTimers()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study", revision: 4);
        using (var v2 = database.CreateProfileStore(SqliteProfileStoreMigrations.All[0], SqliteProfileStoreMigrations.All[1]))
        {
            await v2.SaveProfileAsync(study);
        }

        database.Execute(@"
INSERT INTO session_timers(timer_id, state_version, protection, phase, duration_ticks, consumed_ticks, checkpoint_boot_id,
    checkpoint_has_monotonic, checkpoint_monotonic_ticks, checkpoint_wall_utc_ticks, checkpoint_wall_trusted, elapsed_unverified, expiry_reported)
VALUES ('t1', 1, 'normal', 'running', 6000000000, 0, NULL, 0, 0, 0, 0, 0, 0);");
        Assert.Equal(2, database.UserVersion());
        var before = RowLines(database, "profiles", "session_timers");
        Assert.Equal(2, before.Count);

        await using (var state = OpenState(database))
        {
            Assert.Empty(await state.LoadAllAsync());
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(before, RowLines(database, "profiles", "session_timers"));
        using var profiles = database.CreateProfileStore();
        Assert.Equal([study], await profiles.ListProfilesAsync());
    }

    [Fact]
    public async Task VersionOneDatabase_UpgradesThroughEveryStep()
    {
        using var database = new TempDatabase();
        using (var v1 = database.CreateProfileStore(SqliteProfileStoreMigrations.All[0]))
        {
            await v1.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        }

        Assert.Equal(1, database.UserVersion());
        await using (var state = OpenState(database))
        {
            await state.SetEnabledAsync("clock", false);
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM profiles;"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'session_timers';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM default_exception_overrides;"));
    }

    [Fact]
    public async Task FailedVersionThreeStep_RollsBack_KeepsVersionTwoData_AndALaterOpenSucceeds()
    {
        using var database = new TempDatabase();
        var study = ProfileFixtures.Create("study", "Study");
        using (var v2 = database.CreateProfileStore(SqliteProfileStoreMigrations.All[0], SqliteProfileStoreMigrations.All[1]))
        {
            await v2.SaveProfileAsync(study);
        }

        var before = database.Snapshot();
        using (var failing = database.CreateProfileStore(
            SqliteProfileStoreMigrations.All[0],
            SqliteProfileStoreMigrations.All[1],
            ProfileFixtures.Step(3, "CREATE TABLE active_sessions (session_id TEXT PRIMARY KEY);", new IOException("Simulated failure"))))
        {
            await Assert.ThrowsAsync<IOException>(() => failing.ListProfilesAsync());
        }

        Assert.Equal(before, database.Snapshot());
        Assert.Equal(2, database.UserVersion());
        Assert.Equal(0, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE name = 'active_sessions';"));

        await using (var state = OpenState(database))
        {
            await state.TryAddAsync(Session("s1", "study"));
        }

        Assert.Equal(LatestVersion, database.UserVersion());
        using var profiles = database.CreateProfileStore();
        Assert.Equal([study], await profiles.ListProfilesAsync());
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-1)]
    public async Task UnsupportedDatabaseVersion_IsRefusedWithoutChanges(int version)
    {
        using var database = new TempDatabase();
        await using (var state = OpenState(database))
        {
            await state.TryAddAsync(Session("s1", "study"));
        }

        database.Execute($"PRAGMA user_version = {version};");
        var before = database.Snapshot();

        await using (var state = OpenState(database))
        {
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.LoadAllAsync());
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.TryAddAsync(Session("s2", "sleep")));
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.RemoveAsync("s1"));
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.LoadOverridesAsync());
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.SetEnabledAsync("clock", false));
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.LoadSelectionAsync());
            await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.SetLastUsedAsync(["study"]));
        }

        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task OpenStore_RefusesWritesAfterAnotherBuildUpgrades()
    {
        using var database = new TempDatabase();
        await using var state = OpenState(database);
        await state.TryAddAsync(Session("s1", "study"));

        database.Execute($"PRAGMA user_version = {LatestVersion + 1};");
        var before = database.Snapshot();

        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.TryAddAsync(Session("s2", "sleep")));
        await Assert.ThrowsAsync<ProfileStoreVersionException>(() => state.RemoveAsync("s1"));
        Assert.Equal(before, database.Snapshot());
    }

    [Fact]
    public async Task ProfileStoreAndStateStore_ShareOneFile_WithoutAffectingEachOther()
    {
        using var database = new TempDatabase();
        using var profiles = database.CreateProfileStore();
        await using var state = OpenState(database);
        await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study"));
        await state.TryAddAsync(Session("s1", "study"));
        await profiles.SaveProfileAsync(ProfileFixtures.Create("study", "Study", revision: 2));

        Assert.Equal(["s1"], (await state.LoadAllAsync()).Select(x => x.SessionId));
        Assert.Equal(2, (await profiles.GetProfileAsync("study"))!.Revision);
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM profiles;"));
    }

    private static IReadOnlyList<string> RowLines(TempDatabase database, params string[] tables) =>
        database.Snapshot().Where(line => tables.Any(t => line.StartsWith($"{t} row:", StringComparison.Ordinal))).ToList();

    private static string Row(TempDatabase database, string table, string key) =>
        database.Snapshot().Single(line => line.StartsWith($"{table} row: {key} |", StringComparison.Ordinal));
}
