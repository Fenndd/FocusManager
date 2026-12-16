using System.Reflection;
using FocusManager.Core.Models;
using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Emergency;
using FocusManager.Persistence.Sqlite.Protection;
using Xunit;
using static FocusManager.Persistence.Sqlite.Tests.Protection.ProtectionStateTestData;

namespace FocusManager.Persistence.Sqlite.Tests.Protection;

/// <summary>
/// Schema version 4 (T098): the upgrade from version 3 keeps existing rows, a newer database is refused without changes,
/// and no synchronized type references the protection state.
/// </summary>
public sealed class SqliteProtectionStateMigrationTests
{
    private static readonly string[] ProtectionTables = ["emergency_exit_uses", "started_with_protection", "resumable_exit_waits"];

    // Types whose values must never leave the device through profile sync, notifications or telemetry (T098, L2).
    private static readonly Type[] LocalOnlyTypes =
    [
        typeof(SqliteProtectionStateStore),
        typeof(ResumableExitWait),
        typeof(EmergencyExitConsumeResult),
        typeof(EmergencyExitLedgerSnapshot),
        typeof(VisibleWaitSnapshot)
    ];

    [Fact]
    public async Task Version3Database_UpgradesToVersion4_PreservingExistingRows()
    {
        using var database = new TempDatabase();
        await using (var profiles = database.CreateProfileStore())
        {
            await profiles.InitializeAsync();
        }

        // Existing version 3 data: a profile document, a timer row and a device-local active session.
        database.Execute("""
            INSERT INTO profiles(profile_id, document_schema_version, name, mode, sort_order, revision, deleted, document_json)
            VALUES ('work', 1, 'Work', 'allowlist', 0, 3, 0, '{"name":"Work"}');
            INSERT INTO session_timers(timer_id, state_version, protection, phase, duration_ticks, consumed_ticks,
                checkpoint_boot_id, checkpoint_has_monotonic, checkpoint_monotonic_ticks, checkpoint_wall_utc_ticks,
                checkpoint_wall_trusted, elapsed_unverified, expiry_reported)
            VALUES ('timer-1', 1, 'normal', 'running', 600000000, 100, NULL, 0, 0, 638000000000000000, 1, 0, 0);
            INSERT INTO active_sessions(session_id, state_version, profile_id, trigger_kind, started_at_utc_ticks, planned_end_at_utc_ticks)
            VALUES ('session-1', 1, 'work', 'manual', 638000000000000000, NULL);
            """);

        // Versions 4 (T098), 5 (T090) and 6 (T104) only add tables and indexes, so dropping them and resetting the
        // version gives the exact version 3 file.
        database.Execute("""
            DROP TABLE emergency_exit_uses; DROP TABLE started_with_protection; DROP TABLE resumable_exit_waits;
            DROP TABLE trigger_limit_counters; DROP TABLE trigger_limit_anchors; DROP TABLE trigger_limit_coverage;
            DROP TABLE statistics_sessions; DROP TABLE statistics_usage; DROP TABLE statistics_blocked_attempts;
            DROP TABLE statistics_state;
            PRAGMA user_version = 3;
            """);
        var profileBefore = Dump(database, "profiles");
        var timersBefore = Dump(database, "session_timers");
        var sessionsBefore = Dump(database, "active_sessions");
        Assert.Equal(3, database.UserVersion());

        await using (var store = Open(database))
        {
            Assert.Equal(ProtectionRecordStatus.Valid, (await store.LoadEmergencyExitLedgerAsync()).Status);
            Assert.Equal(
                EmergencyExitConsumeOutcome.Consumed,
                (await store.TryConsumeEmergencyExitAsync(Monday, DayConfig(1))).Outcome);
        }

        Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());
        Assert.Equal(profileBefore, Dump(database, "profiles"));
        Assert.Equal(timersBefore, Dump(database, "session_timers"));
        Assert.Equal(sessionsBefore, Dump(database, "active_sessions"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'emergency_exit_uses';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'started_with_protection';"));
        Assert.Equal(1, database.QueryLong("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'resumable_exit_waits';"));
    }

    [Fact]
    public async Task NewerDatabaseVersion_IsRefused_WithoutChanges()
    {
        using var database = new TempDatabase();
        await using (var store = Open(database))
        {
            await store.SaveExitWaitAsync("session-1", TimeSpan.FromMinutes(5), new VisibleWaitSnapshot(TimeSpan.Zero));
        }

        var newer = SqliteProfileStoreMigrations.All.Count + 1;
        database.Execute($"PRAGMA user_version = {newer};");
        var hashBefore = database.ComputeFileHash();

        // The store is disposed before the hash is read, so its pooled connection does not hold the file open.
        await using (var reopened = Open(database))
        {
            var error = await Assert.ThrowsAsync<ProfileStoreVersionException>(() => reopened.LoadExitWaitAsync("session-1"));
            Assert.Contains($"schema version {newer}", error.Message, StringComparison.Ordinal);
        }

        Assert.Equal(newer, database.UserVersion());
        Assert.Equal(hashBefore, database.ComputeFileHash());
    }

    [Fact]
    public void SynchronizedTypes_DoNotReferenceProtectionState()
    {
        // Profile sync and profile persistence (L2, ADR-0006): public members of these types must not expose local state.
        var syncAssemblies = new[]
        {
            typeof(StoredProfile).Assembly,
            typeof(SqliteProfileStore).Assembly
        };

        var violations = new List<string>();
        foreach (var assembly in syncAssemblies)
        {
            foreach (var type in assembly.GetTypes().Where(type => IsSynchronizedType(type, assembly)))
            {
                foreach (var member in EnumerateMemberTypes(type))
                {
                    if (LocalOnlyTypes.Any(local => References(member.Value, local)))
                    {
                        violations.Add($"{type.FullName}.{member.Key} -> {member.Value.Name}");
                    }
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void ProfileDataModelSchema_DoesNotNameProtectionState()
    {
        // The synchronized profile data model (contracts/) must not describe the device-local protection tables or types.
        var schemaPath = FindContractsSchema();
        var schema = File.ReadAllText(schemaPath);
        foreach (var name in ProtectionTables.Concat(["VisibleWaitSnapshot", "ResumableExitWait", "EmergencyExitLedgerSnapshot"]))
        {
            Assert.DoesNotContain(name, schema, StringComparison.Ordinal);
        }
    }

    private static bool IsSynchronizedType(Type type, Assembly assembly)
    {
        if (!type.IsPublic || type.Namespace is null)
        {
            return false;
        }

        return assembly == typeof(SqliteProfileStore).Assembly
            ? type.Namespace == "FocusManager.Persistence.Sqlite"
            : type.Namespace.StartsWith("FocusManager.Core.Models", StringComparison.Ordinal)
              || type.Namespace.StartsWith("FocusManager.Core.Profiles", StringComparison.Ordinal);
    }

    private static IEnumerable<KeyValuePair<string, Type>> EnumerateMemberTypes(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var property in type.GetProperties(flags))
        {
            yield return new($"{property.Name} (property)", property.PropertyType);
        }

        foreach (var field in type.GetFields(flags))
        {
            yield return new($"{field.Name} (field)", field.FieldType);
        }

        foreach (var method in type.GetMethods(flags))
        {
            yield return new($"{method.Name} (return)", method.ReturnType);
            foreach (var parameter in method.GetParameters())
            {
                yield return new($"{method.Name} (parameter {parameter.Name})", parameter.ParameterType);
            }
        }

        foreach (var constructor in type.GetConstructors(flags))
        {
            foreach (var parameter in constructor.GetParameters())
            {
                yield return new($".ctor (parameter {parameter.Name})", parameter.ParameterType);
            }
        }
    }

    private static bool References(Type type, Type local)
    {
        if (type.HasElementType)
        {
            return References(type.GetElementType()!, local);
        }

        if (type == local || (type.IsGenericType && type.GetGenericTypeDefinition() == local))
        {
            return true;
        }

        return type.IsGenericType && type.GetGenericArguments().Any(argument => References(argument, local));
    }

    private static string FindContractsSchema()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "contracts", "profile-data-model.schema.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("contracts/profile-data-model.schema.json was not found above the test output directory.");
    }
}
