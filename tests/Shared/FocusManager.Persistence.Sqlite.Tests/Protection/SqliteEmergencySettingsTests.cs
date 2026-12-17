using FocusManager.Core.Protection.Levels;
using FocusManager.Persistence.Sqlite.Protection;
using Xunit;
using static FocusManager.Persistence.Sqlite.Tests.Protection.ProtectionStateTestData;

namespace FocusManager.Persistence.Sqlite.Tests.Protection;

public sealed class SqliteEmergencySettingsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LegacySettings_MigrateOnceWithoutResettingUsesOrCopyingCredentials(bool enabled)
    {
        using var database = new TempDatabase();
        using (var connection = database.OpenRawConnection())
        using (var transaction = connection.BeginTransaction())
        {
            foreach (var migration in SqliteProfileStoreMigrations.All.Take(7))
            {
                await migration.ApplyAsync(connection, transaction, CancellationToken.None);
            }

            transaction.Commit();
        }

        database.Execute("""
            PRAGMA user_version=7;
            INSERT INTO emergency_exit_uses VALUES ('2026-12-14',1,1);
            INSERT INTO resumable_exit_waits VALUES ('prior',1,3000000000,1200000000);
            INSERT INTO started_with_protection VALUES
                ('prior-password',1,'{"Level":2,"Friction":null,"Password":{"CodeHash":"synthetic-hash","HashAlgorithm":"pbkdf2-sha256","Salt":"synthetic-salt"},"Strict":null,"WindowsAccountSwitchRestriction":false}'),
                ('prior',1,'{"Level":3,"Friction":null,"Password":null,"Strict":{"EmergencyExit":{"Enabled":true,"MaxUsesPerPeriod":1,"Period":0,"DelayMinutes":5},"UninstallProtectionConsent":true,"BlockSystemSettings":false},"WindowsAccountSwitchRestriction":true}');
            INSERT INTO profiles VALUES
                ('z',1,'z','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":true,"maxUsesPerPeriod":4,"period":"week","delayMinutes":7}}}}'),
                ('b',1,'b','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":true,"maxUsesPerPeriod":100,"period":"day","delayMinutes":7}}}}'),
                ('c',1,'c','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":false,"maxUsesPerPeriod":3,"period":"day","delayMinutes":1}}}}'),
                ('d',1,'d','allowlist',0,1,1,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":true,"maxUsesPerPeriod":3,"period":"day","delayMinutes":2}}}}'),
                ('stringified',1,'stringified','allowlist',0,1,0,json_object('schemaVersion',1,'documentKind','profile',
                    'protection',json_object('level','strict','strict',json_object('emergencyExit',
                    '{"enabled":true,"maxUsesPerPeriod":9,"period":"day","delayMinutes":1}')))),
                ('bad-version',1,'bad-version','allowlist',0,1,0,'{"schemaVersion":true,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":true,"maxUsesPerPeriod":9,"period":"day","delayMinutes":1}}}}'),
                ('bad-flag',1,'bad-flag','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"strict","strict":{"emergencyExit":{"enabled":1,"maxUsesPerPeriod":9,"period":"day","delayMinutes":1}}}}'),
                ('bad',1,'bad','allowlist',0,1,0,'not json'),
                ('a',1,'a','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"normal","strict":{"emergencyExit":{"enabled":true,"maxUsesPerPeriod":9,"period":"day","delayMinutes":1}}}}'),
                ('e',1,'e','allowlist',0,1,0,'{"schemaVersion":1,"documentKind":"profile","protection":{"level":"password","password":{"codeHash":"synthetic-hash"},"friction":{"waitSeconds":3600}}}');
            """);
        if (!enabled)
        {
            database.Execute("""
                UPDATE profiles SET document_json=json_set(document_json,'$.protection.strict.emergencyExit.enabled',json('false'))
                WHERE profile_id IN ('z','b');
                """);
        }

        var expected = enabled ? new EmergencyExitConfig(true, 10, EmergencyExitPeriod.Day, 7)
            : new EmergencyExitConfig(false, 3, EmergencyExitPeriod.Day, 1);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var store = Open(database);
            Assert.Equal(expected, (await store.LoadEmergencyExitSettingsAsync()).Value);
            Assert.Equal(Config(3), (await store.LoadStartedWithProtectionAsync("prior")).Value);
            var password = (await store.LoadStartedWithProtectionAsync("prior-password")).Value!.Password!;
            Assert.Equal(5, password.RecoveryWaitMinutes);
            Assert.True(password.CodeHash == "synthetic-hash" && password.Salt == "synthetic-salt");
            var prior = (await store.LoadExitWaitAsync("prior")).Value!;
            Assert.Equal(TimeSpan.FromMinutes(5), prior.Required);
            Assert.Equal(TimeSpan.FromMinutes(2), prior.Snapshot.Credited);
            Assert.Equal(1, (await store.LoadEmergencyExitLedgerAsync()).Value!.UsesByDate[Monday]);
            Assert.Equal("not json", QueryText(database, "SELECT document_json FROM profiles WHERE profile_id='bad' AND document_schema_version=1;"));
            Assert.Equal(SqliteProfileStoreMigrations.All.Count, database.UserVersion());
            Assert.Equal(9, database.QueryLong("SELECT max_uses FROM legacy_protection_limits WHERE profile_id='a';"));
            Assert.Equal(0, database.QueryLong("SELECT count(*) FROM legacy_protection_limits WHERE profile_id='stringified';"));
            Assert.Equal("true", QueryText(database, "SELECT json_type(document_json,'$.schemaVersion') FROM profiles WHERE profile_id='bad-version' AND document_schema_version=1;"));
            Assert.Equal(0, database.QueryLong("SELECT count(*) FROM legacy_protection_limits WHERE profile_id='bad-version' OR (profile_id='bad-flag' AND enabled IS NOT NULL);"));
            Assert.Equal(8, database.QueryLong("SELECT count(*) FROM profiles WHERE CASE WHEN json_valid(document_json) THEN document_schema_version >= 2 AND json_extract(document_json,'$.protection.strict.emergencyExit') IS NULL END;"));
            Assert.Equal(5, database.QueryLong("SELECT json_extract(document_json,'$.protection.password.recoveryWaitMinutes') FROM profiles WHERE profile_id='e';"));
            Assert.Equal(1800, database.QueryLong("SELECT json_extract(document_json,'$.protection.friction.waitSeconds') FROM profiles WHERE profile_id='e';"));
            Assert.Equal(100, database.QueryLong("SELECT max_uses FROM legacy_protection_limits WHERE profile_id='b';"));
            Assert.Equal(3600, database.QueryLong("SELECT friction_seconds FROM legacy_protection_limits WHERE profile_id='e';"));
            Assert.DoesNotContain("synthetic-hash", Dump(database, "legacy_protection_limits"));
            Assert.Equal("synthetic-hash", QueryText(database, "SELECT json_extract(document_json,'$.protection.password.codeHash') FROM profiles WHERE profile_id='e';"));
        }
    }

    [Fact]
    public async Task CurrentSessionSnapshot_KeepsRecoveryWaitAndRejectsMissingFieldRatherThanDefaulting()
    {
        using var database = new TempDatabase();
        var original = Config(2);
        var config = original with { Password = original.Password! with { RecoveryWaitMinutes = 23 } };
        await using (var store = Open(database))
        {
            await store.SaveStartedWithProtectionAsync("session", config);
        }

        await using var reopened = Open(database);
        Assert.Equal(23, (await reopened.LoadStartedWithProtectionAsync("session")).Value!.Password!.RecoveryWaitMinutes);
        database.Execute("UPDATE started_with_protection SET protection_json=json_remove(protection_json,'$.Password.RecoveryWaitMinutes');");
        Assert.Equal(ProtectionRecordStatus.Corrupt, (await reopened.LoadStartedWithProtectionAsync("session")).Status);
    }

    [Fact]
    public async Task StaleDisabledAndDamagedSettings_CannotChargeOrOverrideTheDeviceAllowance()
    {
        using var database = new TempDatabase();
        await using var first = Open(database);
        await using var second = Open(database);
        var original = (await first.LoadEmergencyExitSettingsAsync()).Value!;
        Assert.Equal(new EmergencyExitConfig(), original);
        await second.SaveEmergencyExitSettingsAsync(WeekConfig(2));
        Assert.Equal(EmergencyExitConsumeOutcome.SettingsChangedOrDisabled, (await first.TryConsumeEmergencyExitAsync(Monday, original)).Outcome);
        var disabled = original with { Enabled = false };
        await second.SaveEmergencyExitSettingsAsync(disabled);
        Assert.Equal(EmergencyExitConsumeOutcome.SettingsChangedOrDisabled, (await first.TryConsumeEmergencyExitAsync(Monday, disabled)).Outcome);
        database.Execute("UPDATE emergency_exit_settings SET settings_json='{}';");
        Assert.Equal(ProtectionRecordStatus.Corrupt, (await first.LoadEmergencyExitSettingsAsync()).Status);
        Assert.Equal(EmergencyExitConsumeOutcome.SettingsCorrupt, (await first.TryConsumeEmergencyExitAsync(Monday, original)).Outcome);
        Assert.Empty((await second.LoadEmergencyExitLedgerAsync()).Value!.UsesByDate);
    }
}
