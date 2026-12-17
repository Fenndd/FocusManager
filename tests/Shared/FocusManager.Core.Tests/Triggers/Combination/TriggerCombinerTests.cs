using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Combination;
using FocusManager.Core.Triggers.Network;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Combination;

public sealed class TriggerCombinerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly IReadOnlyList<SourceDescriptor> Sources =
    [
        new("manual", TriggerKind.Manual),
        new("schedule", TriggerKind.Schedule),
        new("wifi", TriggerKind.NetworkOrLocation)
    ];

    private static ActivationReport Report(string source, TriggerKind kind, ActivationState state, string? occurrence = null, string profile = "p1") =>
        new(source, kind, profile, state, ActivationReasonCode.Unspecified, occurrence);

    private static async Task<(TriggerCombiner Combiner, RecordingActivator Activator)> NewAsync(ProtectionLevel protection = ProtectionLevel.Normal)
    {
        var activator = new RecordingActivator();
        var counter = 0;
        var combiner = new TriggerCombiner(activator, () => $"s{++counter}");
        await combiner.ConfigureProfileAsync(new ProfileTriggerConfiguration("p1", "r1", Sources, protection));
        return (combiner, activator);
    }

    [Fact]
    public async Task FailedStart_KeepsTheReasonAndIsRetriedByReconcile()
    {
        var (combiner, activator) = await NewAsync();
        var failures = 1;
        activator.OnStart = _ => failures-- > 0 ? throw new InvalidOperationException("boom") : Task.CompletedTask;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            combiner.ReportAsync(Report("schedule", TriggerKind.Schedule, ActivationState.Active, "w1")));

        var state = await combiner.GetStateAsync("p1");
        Assert.False(state!.HasSession);
        Assert.Single(state.Reasons);

        var reconciled = await combiner.ReconcileAsync("p1");

        Assert.True(reconciled!.HasSession);
        Assert.Single(activator.Starts);
    }

    [Theory]
    [InlineData(ProtectionLevel.Friction)]
    [InlineData(ProtectionLevel.Password)]
    [InlineData(ProtectionLevel.Strict)]
    public async Task UnknownWifi_DoesNotSetANewRemainingDurationOrChangeTheSession(ProtectionLevel protection)
    {
        var (combiner, activator) = await NewAsync(protection);
        var active = Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active, "c1");
        await combiner.ReportAsync(active with { ProtectedRemaining = TimeSpan.FromMinutes(5) });
        await combiner.ReportAsync(active with
        {
            State = ActivationState.Unavailable, OccurrenceId = null,
            ProtectedRemaining = TimeSpan.FromDays(7)
        });
        var during = (await combiner.GetStateAsync("p1"))!;
        Assert.Equal("s1", during.SessionId);
        Assert.Equal(TriggerKind.NetworkOrLocation, during.SessionKind);
        Assert.Equal("c1", Assert.Single(during.Reasons).OccurrenceId);
        Assert.Equal(TimeSpan.FromMinutes(5), during.ProtectedRemaining);
        Assert.Single(activator.Starts);
        Assert.Empty(activator.Ends);
    }

    [Theory]
    [InlineData(ProtectionLevel.Friction)]
    [InlineData(ProtectionLevel.Password)]
    [InlineData(ProtectionLevel.Strict)]
    public async Task WifiGrace_ExpiresAtOriginalProtectedBoundaryAfterRepeatedUnknown(ProtectionLevel protection)
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromSeconds(100), DateTimeOffset.UnixEpoch);
        var source = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("Fixture"), clock);
        var (combiner, activator) = await NewAsync(protection);
        await combiner.ReportAsync(source.Observe(new WifiObservation.Connected("Fixture")));
        clock.Advance(TimeSpan.FromSeconds(1));
        await combiner.ReportAsync(source.Observe(new WifiObservation.NotConnected(NonWifiTransport.EthernetOnly)));
        Assert.Equal(TimeSpan.FromSeconds(60), (await combiner.GetStateAsync("p1"))!.ProtectedRemaining);

        clock.Advance(TimeSpan.FromSeconds(49));
        await combiner.ReportAsync(source.Observe(new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost)));
        var during = (await combiner.GetStateAsync("p1"))!;
        Assert.Equal("s1", during.SessionId);
        Assert.Equal(TimeSpan.FromSeconds(11), during.ProtectedRemaining);
        Assert.Equal(["wifi"], during.UnavailableSources);
        await combiner.ReportAsync(source.Evaluate() with { ProtectedRemaining = TimeSpan.FromDays(7) });
        Assert.Equal(TimeSpan.FromSeconds(11), (await combiner.GetStateAsync("p1"))!.ProtectedRemaining);

        clock.Advance(TimeSpan.FromSeconds(9));
        await combiner.ReportAsync(source.Observe(new WifiObservation.Connected(null)));
        Assert.Equal(TimeSpan.FromSeconds(2), (await combiner.GetStateAsync("p1"))!.ProtectedRemaining);
        clock.Advance(TimeSpan.FromSeconds(1));
        await combiner.ReportAsync(source.Observe(new WifiObservation.Connected("Other-Fixture")));
        Assert.Equal(TimeSpan.FromSeconds(1), (await combiner.GetStateAsync("p1"))!.ProtectedRemaining);

        clock.Advance(TimeSpan.FromSeconds(1));
        // Simulate an observer that did not publish the sample that first reached the boundary.
        var dropped = source.Observe(new WifiObservation.Unavailable(WifiUnavailableCause.PermissionMissing));
        Assert.Equal(ActivationReasonCode.NetworkGraceExpired, dropped.Reason);
        await combiner.ReportAsync(source.Evaluate());
        var expired = (await combiner.GetStateAsync("p1"))!;
        Assert.False(expired.HasSession);
        Assert.Empty(expired.Reasons);
        Assert.Equal(["wifi"], expired.UnavailableSources);

        clock.Advance(TimeSpan.FromSeconds(9));
        await combiner.ReportAsync(source.Observe(new WifiObservation.NotConnected(NonWifiTransport.VpnOnly)));
        await combiner.ReportAsync(source.Observe(new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost)));
        Assert.False((await combiner.GetStateAsync("p1"))!.HasSession);
        Assert.Single(activator.Starts);
        Assert.Single(activator.Ends);
    }

    [Fact]
    public async Task UnknownNewOccurrence_DoesNotRetainOldOwnershipAfterMissedSamplesOrRemoveManualReason()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromSeconds(100), DateTimeOffset.UnixEpoch);
        var source = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("Fixture"), clock);
        var (combiner, activator) = await NewAsync(ProtectionLevel.Password);
        var first = source.Observe(new WifiObservation.Connected("Fixture"));
        await combiner.ReportAsync(first);
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active));
        await combiner.ReportAsync(source.Observe(new WifiObservation.NotConnected(NonWifiTransport.MobileOnly)));

        clock.Advance(TimeSpan.FromSeconds(60));
        // The source observes a real new match after the original grace elapsed, but this sample is not delivered.
        var second = source.Observe(new WifiObservation.Connected("Fixture"));
        Assert.NotEqual(first.OccurrenceId, second.OccurrenceId);
        await combiner.ReportAsync(source.Observe(new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost)));

        var during = (await combiner.GetStateAsync("p1"))!;
        Assert.Equal("s1", during.SessionId);
        Assert.Equal("manual", Assert.Single(during.Reasons).SourceId);
        Assert.Equal(["wifi"], during.UnavailableSources);
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Inactive));
        await combiner.ReportAsync(source.Evaluate());
        Assert.False((await combiner.GetStateAsync("p1"))!.HasSession);
        Assert.Single(activator.Starts);
        Assert.Single(activator.Ends);
    }

    [Fact]
    public async Task WifiGraceExpiry_OnlyClearsTheBoundNetworkInAMixedBatch()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromSeconds(100), DateTimeOffset.UnixEpoch);
        var first = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("Fixture"), clock);
        var other = new WifiActivationSource("other-wifi", "p1", new WifiTriggerConfig("Other-Fixture"), clock);
        var (combiner, activator) = await NewAsync(ProtectionLevel.Friction);
        await combiner.ConfigureProfileAsync(new ProfileTriggerConfiguration("p1", "r2",
            [.. Sources, new SourceDescriptor("other-wifi", TriggerKind.NetworkOrLocation)], ProtectionLevel.Friction));
        await combiner.ReportBatchAsync([
            first.Observe(new WifiObservation.Connected("Fixture")),
            other.Observe(new WifiObservation.NotConnected())
        ]);

        await combiner.ReportBatchAsync([
            first.Observe(new WifiObservation.Connected("Other-Fixture")),
            other.Observe(new WifiObservation.Connected("Other-Fixture"))
        ]);
        clock.Advance(TimeSpan.FromSeconds(60));
        await combiner.ReportBatchAsync([
            first.Observe(new WifiObservation.Unavailable(WifiUnavailableCause.ObservationLost)),
            other.Evaluate()
        ]);

        var during = (await combiner.GetStateAsync("p1"))!;
        Assert.Equal("s1", during.SessionId);
        Assert.Equal("other-wifi", Assert.Single(during.Reasons).SourceId);
        Assert.Equal(["wifi"], during.UnavailableSources);
        Assert.Single(activator.Starts);
        Assert.Empty(activator.Ends);
    }

    [Fact]
    public async Task UnknownOrGraceAfterAFailedNetworkStart_CannotTakeOwnershipOfAManualSession()
    {
        var (combiner, activator) = await NewAsync(ProtectionLevel.Strict);
        activator.OnStart = request => request.TriggerKind == TriggerKind.NetworkOrLocation
            ? throw new InvalidOperationException("synthetic start failure") : Task.CompletedTask;
        var observed = Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active, "c1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => combiner.ReportAsync(observed));
        await combiner.ReportAsync(observed with { Reason = ActivationReasonCode.NetworkGraceHold });
        Assert.Empty(activator.Starts);
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active));
        await combiner.ReportAsync(observed with { State = ActivationState.Unavailable });
        Assert.Equal("manual", Assert.Single((await combiner.GetStateAsync("p1"))!.Reasons).SourceId);
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Inactive));
        Assert.Single(activator.Starts);
        Assert.Single(activator.Ends);
    }

    [Fact]
    public async Task FailedEndByUser_ChangesNothing()
    {
        var (combiner, activator) = await NewAsync();
        await combiner.ReportAsync(Report("schedule", TriggerKind.Schedule, ActivationState.Active, "w1"));
        activator.OnEnd = _ => throw new InvalidOperationException("boom");

        await Assert.ThrowsAsync<InvalidOperationException>(() => combiner.EndByUserAsync("p1"));

        var state = await combiner.GetStateAsync("p1");
        Assert.True(state!.HasSession);
        Assert.Empty(state.SuppressedSources);
    }

    [Fact]
    public async Task FailedEnd_IsRetriedByReconcile()
    {
        var (combiner, activator) = await NewAsync();
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active));
        var failures = 1;
        activator.OnEnd = _ => failures-- > 0 ? throw new InvalidOperationException("boom") : Task.CompletedTask;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Inactive)));
        Assert.True((await combiner.GetStateAsync("p1"))!.HasSession);

        var state = await combiner.ReconcileAsync("p1");

        Assert.False(state!.HasSession);
        Assert.Single(activator.Ends);
    }

    [Fact]
    public async Task DuplicateSourceInOneBatch_IsRejected()
    {
        var (combiner, _) = await NewAsync();
        var reports = new[]
        {
            Report("manual", TriggerKind.Manual, ActivationState.Active),
            Report("manual", TriggerKind.Manual, ActivationState.Inactive)
        };

        await Assert.ThrowsAsync<ArgumentException>(() => combiner.ReportBatchAsync(reports));
    }

    [Fact]
    public async Task DuplicateSourceIdsInConfiguration_AreRejected()
    {
        var combiner = new TriggerCombiner(new RecordingActivator());
        var configuration = new ProfileTriggerConfiguration(
            "p1",
            "r1",
            [new SourceDescriptor("a", TriggerKind.Manual), new SourceDescriptor("a", TriggerKind.Schedule)],
            ProtectionLevel.Normal);

        await Assert.ThrowsAsync<ArgumentException>(() => combiner.ConfigureProfileAsync(configuration));
    }

    [Fact]
    public async Task ProfileWithSession_CannotBeRemoved_ButCanAfterItEnds()
    {
        var (combiner, _) = await NewAsync();
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active));

        Assert.Equal(ConfigurationResult.RejectedActiveProfile, await combiner.RemoveProfileAsync("p1"));

        await combiner.EndByUserAsync("p1");

        Assert.Equal(ConfigurationResult.Applied, await combiner.RemoveProfileAsync("p1"));
        Assert.Null(await combiner.GetStateAsync("p1"));
        Assert.Equal(ConfigurationResult.Unchanged, await combiner.RemoveProfileAsync("p1"));
    }

    [Fact]
    public async Task UnknownProfile_ReturnsNeutralResults()
    {
        var (combiner, _) = await NewAsync();

        Assert.Equal(EndByUserResult.UnknownProfile, await combiner.EndByUserAsync("nope"));
        Assert.Null(await combiner.ReconcileAsync("nope"));
        Assert.False(await combiner.RestoreSessionAsync("nope", "s", TriggerKind.Manual));
        var result = await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active, profile: "nope"));
        Assert.Equal(1, result.Ignored);
    }

    [Fact]
    public async Task ConcurrentReports_StartExactlyOneSession()
    {
        var (combiner, activator) = await NewAsync();
        var reports = new[]
        {
            Report("manual", TriggerKind.Manual, ActivationState.Active),
            Report("schedule", TriggerKind.Schedule, ActivationState.Active, "w1"),
            Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active, "c1")
        };

        await Task.WhenAll(Enumerable.Range(0, 30).Select(i => Task.Run(() => combiner.ReportAsync(reports[i % 3])))).WaitAsync(Timeout);

        Assert.Single(activator.Starts);
        Assert.Empty(activator.Ends);
        Assert.Equal(3, (await combiner.GetStateAsync("p1"))!.Reasons.Count);
    }

    [Fact]
    public async Task SessionIdentity_StaysTheSameWhileReasonsChange()
    {
        var (combiner, activator) = await NewAsync();

        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Active));
        await combiner.ReportAsync(Report("schedule", TriggerKind.Schedule, ActivationState.Active, "w1"));
        await combiner.ReportAsync(Report("manual", TriggerKind.Manual, ActivationState.Inactive));
        await combiner.ReportAsync(Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active, "c1"));

        var state = await combiner.GetStateAsync("p1");
        Assert.Equal("s1", state!.SessionId);
        Assert.Equal(TriggerKind.Manual, state.SessionKind);
        Assert.Single(activator.Starts);
    }

    [Fact]
    public async Task EndByUser_WithoutOccurrenceId_IsLiftedOnlyByAnInactiveReport()
    {
        var (combiner, activator) = await NewAsync();
        await combiner.ReportAsync(Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active));
        await combiner.EndByUserAsync("p1");

        await combiner.ReportAsync(Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active));
        Assert.Single(activator.Starts);

        await combiner.ReportAsync(Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Inactive));
        await combiner.ReportAsync(Report("wifi", TriggerKind.NetworkOrLocation, ActivationState.Active));
        Assert.Equal(2, activator.Starts.Count);
    }

    [Fact]
    public void KindPriority_ListsManualFirst()
    {
        var ordered = Enum.GetValues<TriggerKind>().OrderBy(TriggerKindOrder.Priority).ToList();

        Assert.Equal(TriggerKind.Manual, ordered[0]);
        Assert.Equal(TriggerKind.Schedule, ordered[1]);
        Assert.Equal(TriggerKind.NetworkOrLocation, ordered[2]);
        Assert.Equal(Enum.GetValues<TriggerKind>().Length, ordered.Distinct().Count());
    }

    [Fact]
    public async Task ScheduleAndWifiSources_FeedTheCombiner()
    {
        var clock = new FocusManager.Core.Tests.Time.FakeProtectedClock(
            "boot-1", TimeSpan.FromSeconds(1000), DateTimeOffset.Parse("2026-12-14T08:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        var zones = new FocusManager.Core.Tests.Triggers.Schedule.MutableTimeZoneProvider(TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava"));
        var schedule = new FocusManager.Core.Triggers.Schedule.ScheduleActivationSource(
            "schedule",
            "p1",
            [new FocusManager.Core.Triggers.Schedule.ScheduleWindow("w1", true, [DayOfWeek.Monday], new TimeOnly(9, 0), new TimeOnly(10, 0))],
            clock,
            zones);
        var wifi = new FocusManager.Core.Triggers.Network.WifiActivationSource(
            "wifi", "p1", new FocusManager.Core.Triggers.Network.WifiTriggerConfig("UniWiFi"), clock);
        var (combiner, activator) = await NewAsync();

        await combiner.ReportBatchAsync([schedule.Evaluate(), wifi.Observe(new FocusManager.Core.Triggers.Network.WifiObservation.Connected("UniWiFi"))]);
        Assert.Equal(TriggerKind.Schedule, activator.Starts.Single().TriggerKind);

        clock.Advance(TimeSpan.FromHours(1));
        await combiner.ReportBatchAsync([schedule.Evaluate(), wifi.Evaluate()]);
        var state = await combiner.GetStateAsync("p1");
        Assert.True(state!.HasSession);
        Assert.Equal(["wifi"], state.Reasons.Select(r => r.SourceId));

        // The user ends the session; the connected network and the already-run window stay suppressed.
        await combiner.EndByUserAsync("p1");
        await combiner.ReportBatchAsync([schedule.Evaluate(), wifi.Evaluate()]);
        Assert.Single(activator.Starts);
    }
}
