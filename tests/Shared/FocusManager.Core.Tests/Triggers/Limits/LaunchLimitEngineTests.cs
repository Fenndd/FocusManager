using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Limits;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>
/// Engine-level behavior of <see cref="LaunchLimitEngine"/> beyond the vector suite (T090): events kept through a storage
/// failure and applied exactly once, argument validation and the activation mapping.
/// </summary>
public sealed class LaunchLimitEngineTests
{
    private static readonly DateTimeOffset Noon = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 3, 10);
    private static readonly LaunchLimit Limit = new("L1", "p1", "a", 3);

    private static ProtectedTimeReading At(int seconds) => new(
        ProtectedTimeSources.Monotonic | ProtectedTimeSources.WallClock | ProtectedTimeSources.BootIdentifier,
        "boot-1",
        TimeSpan.FromHours(1) + TimeSpan.FromSeconds(seconds),
        Noon.AddSeconds(seconds));

    private static LaunchEvent Open(int seconds, string target = "a") => new(target, LaunchEventKind.DeliberateOpen, At(seconds));

    private static (LaunchLimitEngine Engine, QueueLaunchPort Port, InMemoryLimitLedgerStore Store, FaultInjectingLedgerStore Faulty) Create()
    {
        var store = new InMemoryLimitLedgerStore();
        var faulty = new FaultInjectingLedgerStore(store);
        var port = new QueueLaunchPort();
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), Noon.AddHours(1));
        return (new LaunchLimitEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, faulty), port, store, faulty);
    }

    [Theory]
    [InlineData(LedgerFault.BeforeStep)]
    [InlineData(LedgerFault.AtCommit)]
    public async Task StorageFailure_KeepsTheLaunch_AndTheRetryCountsItExactlyOnce(LedgerFault fault)
    {
        var (engine, port, store, faulty) = Create();
        port.Add(Open(0));

        faulty.Next = fault;
        await Assert.ThrowsAsync<IOException>(() => engine.TickAsync([Limit]));
        Assert.Equal(LimitRowStatus.Missing, store.RowStatus(new LimitCounterKey("L1", Monday, LimitCounter.Launches)));
        Assert.Equal(LimitRowStatus.Missing, (await store.ReadAnchorAsync("L1", "a")).Status);

        var retry = await engine.TickAsync([Limit]);
        Assert.Equal(LaunchOutcome.Counted, retry.Results.Single().Outcome);
        Assert.Equal(1, retry.Statuses.Single().Launches);

        var again = await engine.TickAsync([Limit]);
        Assert.Empty(again.Results);
        Assert.Equal(1, again.Statuses.Single().Launches);
    }

    [Fact]
    public async Task StorageFailureOfOneLimit_DoesNotLoseTheLaunchesOfAnotherLimit()
    {
        var other = new LaunchLimit("L2", "p1", "b", 3);
        var (engine, port, _, faulty) = Create();
        port.Add(Open(0, "a"));
        port.Add(Open(1, "b"));

        faulty.Next = LedgerFault.BeforeStep;
        await Assert.ThrowsAsync<IOException>(() => engine.TickAsync([Limit, other]));
        var result = await engine.TickAsync([Limit, other]);

        Assert.All(result.Results, r => Assert.Equal(LaunchOutcome.Counted, r.Outcome));
        Assert.Equal(2, result.Results.Count);
        Assert.All(result.Statuses, s => Assert.Equal(1, s.Launches));
    }

    [Fact]
    public async Task ARetainedLaunch_KeepsItsPlaceBeforeLaterEvents()
    {
        var one = Limit with { MaxLaunchesPerDay = 1 };
        var (engine, port, _, faulty) = Create();
        port.Add(Open(0));
        faulty.Next = LedgerFault.AtCommit;
        await Assert.ThrowsAsync<IOException>(() => engine.TickAsync([one]));
        port.Add(Open(60));

        var result = await engine.TickAsync([one]);

        Assert.Equal([LaunchOutcome.Counted, LaunchOutcome.Denied], result.Results.Select(r => r.Outcome));
    }

    [Fact]
    public async Task UnreadableRow_ReportsUnavailable_AndTheLaunchIsCountedOnceTheRowIsGone()
    {
        var (engine, port, store, _) = Create();
        store.DamageTargetLaunches(LimitTarget.App("a"), Monday, LimitRowStatus.Corrupt);
        port.Add(Open(0));

        var blocked = await engine.TickAsync([Limit]);
        Assert.Equal(LaunchOutcome.Unavailable, blocked.Results.Single().Outcome);
        Assert.Equal(LaunchLimitState.Unavailable, blocked.Statuses.Single().State);

        store.RepairTargetLaunches(LimitTarget.App("a"), Monday);
        var result = await engine.TickAsync([Limit]);

        Assert.Equal(LaunchOutcome.Counted, result.Results.Single().Outcome);
        Assert.Equal(1, result.Statuses.Single().Launches);
    }

    [Fact]
    public async Task NoLimitAndRepeatedTimestampsStillCount_ButRedeliveryDoesNot()
    {
        var (engine, port, store, _) = Create();
        var once = Open(0);
        port.Add(once);
        port.Add(Open(0));
        Assert.All((await engine.TickAsync([])).Results, result => Assert.Equal(LaunchOutcome.Counted, result.Outcome));
        var replay = Open(0) with { EventId = once.EventId };
        port.Add(replay);
        port.Add(Open(0));
        port.Add(Open(0));
        var result = await engine.TickAsync([Limit with { MaxLaunchesPerDay = 2 }, Limit with { LimitId = "more" }]);
        Assert.True(result.Results[0].IsRedelivery);
        Assert.Equal([LaunchOutcome.Counted, LaunchOutcome.Denied, LaunchOutcome.Denied], result.Results.Select(x => x.Outcome));
        Assert.Equal(new TargetLaunchCounts(2, 2), store.ReadTargetLaunches(LimitTarget.App("a"), Monday).Counts);
        await engine.RemoveLimitAsync("L1");
        Assert.Equal(new TargetLaunchCounts(2, 2), store.ReadTargetLaunches(LimitTarget.App("a"), Monday).Counts);
    }

    [Fact]
    public async Task KnownTargetBlock_CountsTheDeniedAttemptEvenWithoutALaunchLimit()
    {
        var (engine, port, store, _) = Create();
        var blocked = Open(0) with { TargetAlreadyBlocked = true };
        port.Add(blocked);
        port.Add(Open(0, "uneffected"));
        port.Add(blocked);
        var result = await engine.TickAsync([]);

        Assert.Equal([LaunchOutcome.Denied, LaunchOutcome.Counted, LaunchOutcome.Denied], result.Results.Select(x => x.Outcome));
        Assert.True(result.Results[2].IsRedelivery);
        Assert.Equal(new TargetLaunchCounts(0, 1), store.ReadTargetLaunches(LimitTarget.App("a"), Monday).Counts);
        Assert.Equal(new TargetLaunchCounts(1, 0), store.ReadTargetLaunches(LimitTarget.App("uneffected"), Monday).Counts);
    }

    [Fact]
    public async Task InvalidLimits_AreRejected()
    {
        var (engine, _, _, _) = Create();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => engine.TickAsync([Limit with { MaxLaunchesPerDay = 0 }]));
        await Assert.ThrowsAsync<ArgumentException>(() => engine.TickAsync([Limit, Limit]));
        await Assert.ThrowsAsync<ArgumentException>(() => engine.TickAsync([Limit with { TargetId = "" }]));
    }

    [Fact]
    public async Task ActivationSource_MapsTheCachedStatus()
    {
        var (engine, port, store, _) = Create();
        var one = Limit with { MaxLaunchesPerDay = 1 };
        var source = new LaunchLimitActivationSource(engine, "L1", "p1");

        Assert.Equal(ActivationState.Unavailable, source.Evaluate().State);

        await engine.TickAsync([one]);
        Assert.Equal(ActivationState.Inactive, source.Evaluate().State);

        port.Add(Open(0));
        await engine.TickAsync([one]);
        var reached = source.Evaluate();
        Assert.Equal(ActivationState.Active, reached.State);
        Assert.Equal("2026-03-10", reached.OccurrenceId);
        Assert.Equal(TriggerKind.LaunchLimit, reached.Kind);
        Assert.Equal(ActivationEffect.TargetBlock, reached.Effect);
        Assert.Equal(ActivationReasonCode.LaunchLimitReached, reached.Reason);
        Assert.Equal([LimitTarget.App("a")], reached.BlockedTargets);

        store.DamageTargetLaunches(LimitTarget.App("a"), Monday, LimitRowStatus.Corrupt);
        await engine.TickAsync([one]);
        Assert.Equal(ActivationState.Unavailable, source.Evaluate().State);
    }
}
