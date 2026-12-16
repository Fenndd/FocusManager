using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Limits;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Limits;

/// <summary>
/// Engine-level behavior of <see cref="TimeBudgetEngine"/> beyond the vector suite (T090): overlap counted once across ticks,
/// restarts and reboots, intervals kept through a storage failure, argument validation and the activation mapping.
/// </summary>
public sealed class TimeBudgetEngineTests
{
    private static readonly DateTimeOffset Noon = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 3, 10);
    private static readonly LimitTargetKind[] App = [LimitTargetKind.App];

    private static readonly TimeBudgetLimit Limit = new("L1", "p1", LimitTargetKind.App, ["a"], TimeSpan.FromSeconds(1000));

    private static ProtectedTimeReading At(int seconds, string bootId = "boot-1") => new(
        ProtectedTimeSources.Monotonic | ProtectedTimeSources.WallClock | ProtectedTimeSources.BootIdentifier,
        bootId,
        TimeSpan.FromHours(1) + TimeSpan.FromSeconds(seconds),
        Noon.AddSeconds(seconds));

    private static UsageInterval Interval(int from, int to, string target = "a", string bootId = "boot-1") =>
        new(target, At(from, bootId), At(to, bootId));

    private static (TimeBudgetEngine Engine, QueueUsagePort Port, InMemoryLimitLedgerStore Store) Create(
        ILimitLedgerStore? wrapper = null, InMemoryLimitLedgerStore? store = null, DateTimeOffset? wall = null, FakeProtectedClock? clock = null)
    {
        store ??= new InMemoryLimitLedgerStore();
        var port = new QueueUsagePort();
        clock ??= new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), wall ?? Noon.AddHours(1));
        return (new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, wrapper ?? store, App), port, store);
    }

    private static async Task<TimeBudgetStatus> TickAsync(TimeBudgetEngine engine, params TimeBudgetLimit[] limits) =>
        (await engine.TickAsync(limits.Length == 0 ? [Limit] : limits))[0];

    [Fact]
    public async Task OverlapDeliveredInSuccessiveTicks_CountsOnce_AndDoesNotExhaustThePriorTotal()
    {
        var (engine, port, _) = Create();
        port.Add(Interval(0, 600));
        await TickAsync(engine);
        port.Add(Interval(300, 900));

        var status = await TickAsync(engine);

        Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
        Assert.Equal(TimeBudgetState.Running, status.State);
    }

    [Fact]
    public async Task EarlierIntervalDeliveredLate_AddsOnlyTheUncoveredPart()
    {
        var (engine, port, _) = Create();
        port.Add(Interval(300, 900));
        await TickAsync(engine);
        port.Add(Interval(0, 600));

        Assert.Equal(TimeSpan.FromSeconds(900), (await TickAsync(engine)).Consumed);
    }

    [Fact]
    public async Task IntervalInsideCoveredSpan_AddsNothing_AndAGapStaysUncovered()
    {
        var (engine, port, store) = Create();
        port.Add(Interval(0, 600));
        port.Add(Interval(900, 1200));
        await TickAsync(engine);
        port.Add(Interval(100, 500));
        Assert.Equal(TimeSpan.FromSeconds(900), (await TickAsync(engine)).Consumed);
        Assert.Equal(2, store.Coverage("L1").Count);

        port.Add(Interval(500, 1000));
        var status = await TickAsync(engine);

        Assert.Equal(TimeSpan.FromSeconds(1200), status.Consumed);
        Assert.Equal(TimeBudgetState.Exhausted, status.State);
        Assert.Single(store.Coverage("L1"));
    }

    [Fact]
    public async Task OverlapAcrossRestart_CountsOnce()
    {
        var (first, port, store) = Create();
        port.Add(Interval(0, 600));
        await TickAsync(first);

        var (second, port2, _) = Create(store: store);
        port2.Add(Interval(300, 900));

        Assert.Equal(TimeSpan.FromSeconds(900), (await TickAsync(second)).Consumed);
    }

    [Fact]
    public async Task SameMonotonicValuesInAnotherBoot_AreNotOverlap()
    {
        var (engine, port, _) = Create();
        port.Add(Interval(0, 600));
        await TickAsync(engine);
        port.Add(Interval(0, 600, bootId: "boot-2"));

        Assert.Equal(TimeSpan.FromSeconds(1200), (await TickAsync(engine)).Consumed);
    }

    [Fact]
    public async Task GroupMembersOverlappingAcrossTicks_CountTheUnion()
    {
        var group = new TimeBudgetLimit("G1", "p1", LimitTargetKind.Group, ["a", "b"], TimeSpan.FromSeconds(1000));
        var (engine, port, _) = Create();
        var kinds = new[] { LimitTargetKind.Group };
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), Noon.AddHours(1));
        engine = new TimeBudgetEngine(clock, new ZoneHolder(TimeZoneInfo.Utc), port, new InMemoryLimitLedgerStore(), kinds);
        port.Add(Interval(0, 600, "a"));
        await TickAsync(engine, group);
        port.Add(Interval(300, 900, "b"));

        Assert.Equal(TimeSpan.FromSeconds(900), (await TickAsync(engine, group)).Consumed);
    }

    [Fact]
    public async Task OverlapAcrossDeviceMidnight_ChargesEachDateOnce()
    {
        // 23:50 to 00:10 (1200 s) is charged first; 00:05 to 00:20 then adds only 00:10 to 00:20 to the new date.
        var midnight = new DateTimeOffset(2026, 3, 11, 0, 0, 0, TimeSpan.Zero);
        ProtectedTimeReading Reading(DateTimeOffset wall) => new(
            ProtectedTimeSources.Monotonic | ProtectedTimeSources.WallClock | ProtectedTimeSources.BootIdentifier,
            "boot-1",
            TimeSpan.FromHours(1) + (wall - midnight),
            wall);

        var (engine, port, store) = Create(wall: midnight.AddMinutes(30));
        var limit = Limit with { Allowance = TimeSpan.FromHours(1) };
        port.Add(new UsageInterval("a", Reading(midnight.AddMinutes(-10)), Reading(midnight.AddMinutes(10))));
        await TickAsync(engine, limit);
        port.Add(new UsageInterval("a", Reading(midnight.AddMinutes(5)), Reading(midnight.AddMinutes(20))));

        var status = await TickAsync(engine, limit);

        Assert.Equal(new DateOnly(2026, 3, 11), status.DeviceDate);
        Assert.Equal(TimeSpan.FromMinutes(20), status.Consumed);
        Assert.Equal(TimeSpan.FromMinutes(10).Ticks, store.Value(new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks)));
    }

    [Fact]
    public async Task WallClockMovedForwardAndBack_DoesNotDropCoverage_SoOverlapStillCountsOnce()
    {
        // Monday 0-600 s is charged while the clock is three days ahead; after the clock returns, 300-900 s overlaps it.
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), Noon.AddHours(1));
        var (engine, port, store) = Create(clock: clock);
        clock.SetWallClock(TimeSpan.FromDays(3));
        port.Add(Interval(0, 600));
        await TickAsync(engine);
        Assert.Single(store.Coverage("L1"));

        clock.SetWallClock(TimeSpan.FromDays(-3));
        port.Add(Interval(300, 900));
        var status = await TickAsync(engine);

        Assert.Equal(TimeSpan.FromSeconds(900), status.Consumed);
        Assert.Equal(TimeBudgetState.Running, status.State);
        Assert.Equal(new DateOnly(2026, 3, 10), status.DeviceDate);
    }

    [Fact]
    public async Task WallClockMovedFarForward_DoesNotPruneAnything()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), Noon.AddHours(1));
        var (engine, port, store) = Create(clock: clock);
        port.Add(Interval(0, 600));
        await TickAsync(engine);

        clock.SetWallClock(TimeSpan.FromDays(400));
        port.Add(Interval(900, 1000));
        await TickAsync(engine);

        Assert.Equal(2, store.Coverage("L1").Count);
    }

    [Fact]
    public async Task CoverageOlderThanTheMonotonicWindowOfTheCurrentBoot_IsDropped()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(2), Noon.AddHours(1));
        var (engine, port, store) = Create(clock: clock);
        port.Add(Interval(0, 600));
        await TickAsync(engine);
        Assert.Single(store.Coverage("L1"));

        clock.Advance(TimeSpan.FromDays(3));
        var later = (int)TimeSpan.FromDays(3).TotalSeconds;
        port.Add(Interval(later, later + 60));
        await TickAsync(engine);

        var kept = Assert.Single(store.Coverage("L1"));
        Assert.Equal(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(later), kept.Start.Monotonic);
    }

    [Fact]
    public async Task OnlyTheMostRecentlyExtendedBoots_KeepTheirCoverage_InRecencyOrder()
    {
        var (engine, port, store) = Create();
        foreach (var boot in new[] { "b1", "b2", "b3", "b4", "b5", "b6" })
        {
            port.Add(Interval(0, 60, bootId: boot));
            await TickAsync(engine);
        }

        Assert.Equal(["b3", "b4", "b5", "b6"], store.Coverage("L1").Select(c => c.BootId).Distinct());

        // Extending an older kept boot makes it the most recent.
        port.Add(Interval(100, 160, bootId: "b3"));
        await TickAsync(engine);
        Assert.Equal(["b4", "b5", "b6", "b3"], store.Coverage("L1").Select(c => c.BootId).Distinct());

        port.Add(Interval(0, 60, bootId: "b7"));
        await TickAsync(engine);
        Assert.Equal(["b5", "b6", "b3", "b7"], store.Coverage("L1").Select(c => c.BootId).Distinct());
    }

    [Theory]
    [InlineData(LedgerFault.BeforeStep)]
    [InlineData(LedgerFault.AtCommit)]
    public async Task StorageFailure_KeepsTheInterval_AndTheRetryAppliesItExactlyOnce(LedgerFault fault)
    {
        var inner = new InMemoryLimitLedgerStore();
        var faulty = new FaultInjectingLedgerStore(inner);
        var (engine, port, _) = Create(faulty, inner);
        port.Add(Interval(0, 600));

        faulty.Next = fault;
        await Assert.ThrowsAsync<IOException>(() => engine.TickAsync([Limit]));
        Assert.Equal(LimitRowStatus.Missing, inner.RowStatus(new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks)));
        Assert.Empty(inner.Coverage("L1"));

        Assert.Equal(TimeSpan.FromSeconds(600), (await TickAsync(engine)).Consumed);
        Assert.Equal(TimeSpan.FromSeconds(600), (await TickAsync(engine)).Consumed);
    }

    [Fact]
    public async Task StorageFailureOfOneLimit_DoesNotLoseTheIntervalsOfAnotherLimit()
    {
        var other = new TimeBudgetLimit("L2", "p1", LimitTargetKind.App, ["b"], TimeSpan.FromSeconds(1000));
        var inner = new InMemoryLimitLedgerStore();
        var faulty = new FaultInjectingLedgerStore(inner);
        var (engine, port, _) = Create(faulty, inner);
        port.Add(Interval(0, 600, "a"));
        port.Add(Interval(0, 300, "b"));

        faulty.Next = LedgerFault.BeforeStep;
        await Assert.ThrowsAsync<IOException>(() => engine.TickAsync([Limit, other]));
        var statuses = await engine.TickAsync([Limit, other]);

        Assert.Equal(TimeSpan.FromSeconds(600), statuses[0].Consumed);
        Assert.Equal(TimeSpan.FromSeconds(300), statuses[1].Consumed);
    }

    [Fact]
    public async Task UnreadableRow_ReportsUnavailable_KeepsTheInterval_AndAppliesItOnceTheRowIsGone()
    {
        var (engine, port, store) = Create();
        store.SetCoverageStatus("L1", LimitRowStatus.Corrupt);
        port.Add(Interval(0, 600));

        Assert.Equal(TimeBudgetState.Unavailable, (await TickAsync(engine)).State);
        Assert.Equal(LimitRowStatus.Missing, store.RowStatus(new LimitCounterKey("L1", Monday, LimitCounter.UsageTicks)));

        await store.DeleteLimitAsync("L1");
        var status = await TickAsync(engine);

        Assert.Equal(TimeBudgetState.Running, status.State);
        Assert.Equal(TimeSpan.FromSeconds(600), status.Consumed);
    }

    [Fact]
    public async Task InvalidLimits_AreRejected()
    {
        var (engine, _, _) = Create();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => engine.TickAsync([Limit with { Allowance = TimeSpan.Zero }]));
        await Assert.ThrowsAsync<ArgumentException>(() => engine.TickAsync([Limit, Limit]));
        await Assert.ThrowsAsync<ArgumentException>(() => engine.TickAsync([Limit with { ProfileId = "" }]));
    }

    [Fact]
    public async Task ActivationSource_MapsTheCachedStatus()
    {
        var (engine, port, _) = Create();
        var source = new TimeBudgetActivationSource(engine, "L1", "p1");

        Assert.Equal(ActivationState.Unavailable, source.Evaluate().State);

        await TickAsync(engine);
        Assert.Equal(ActivationState.Inactive, source.Evaluate().State);

        port.Add(Interval(0, 1000));
        await TickAsync(engine);
        var exhausted = source.Evaluate();
        Assert.Equal(ActivationState.Active, exhausted.State);
        Assert.Equal("2026-03-10", exhausted.OccurrenceId);
        Assert.Equal(TriggerKind.TimeLimit, exhausted.Kind);

        var unsupported = Limit with { LimitId = "L2", Kind = LimitTargetKind.Website };
        await engine.TickAsync([unsupported]);
        Assert.Equal(ActivationState.Unavailable, new TimeBudgetActivationSource(engine, "L2", "p1").Evaluate().State);
    }
}
