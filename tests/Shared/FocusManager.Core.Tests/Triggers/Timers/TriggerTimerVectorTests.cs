using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Timers;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Timers;

/// <summary>T088 timer vectors and engine checks with an in-memory store and the fake clock.</summary>
public sealed class TriggerTimerVectorTests
{
    public static IEnumerable<object[]> Cases() => TimerVectorRunner.CaseIds();

    [Theory]
    [MemberData(nameof(Cases))]
    public Task VectorCase_Passes(string caseId) => TimerVectorRunner.RunAsync(caseId, new InMemoryTimerData());

    [Fact]
    public void VectorFile_CoversRequiredScenarios()
    {
        var ids = Cases().Select(x => (string)x[0]).ToHashSet();
        Assert.Superset(
            new HashSet<string>
            {
                "wall-clock-backward-minutes-hours-days", "wall-clock-forward-minutes-hours-days", "daylight-saving-shift",
                "suspend-counts-toward-duration", "reboot-without-trusted-time-retains-remaining",
                "reboot-with-trusted-time-counts-downtime", "repeated-restarts-same-boot", "expired-while-process-down",
                "duration-range", "extension-whole-duration-cap", "stored-state-corrupt", "stored-state-newer-version",
                "stored-state-missing"
            },
            ids);
        Assert.Equal(ids.Count, Cases().Count());
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(10)]
    public async Task WallClockChangesOfDays_NeverChangeRemainingOrExpiry(int days)
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.FromHours(1), new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero), wallClockTrusted: true);
        var data = new InMemoryTimerData();
        var engine = new SessionTimerEngine(clock, data.OpenStore(), new NullListener());
        await engine.StartAsync("t", TimeSpan.FromHours(2), SessionTimerProtection.Strict);

        clock.Advance(TimeSpan.FromMinutes(30));
        clock.SetWallClock(TimeSpan.FromDays(days));
        await engine.TickAsync();

        var status = await engine.GetStatusAsync("t");
        Assert.Equal(SessionTimerStatusKind.Running, status.Kind);
        Assert.Equal(TimeSpan.FromMinutes(90), status.Remaining);
        Assert.False(status.ElapsedUnverified);
    }

    [Fact]
    public async Task VeryLargeExtension_IsRejectedWithoutOverflow()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.Zero, DateTimeOffset.UnixEpoch);
        var engine = new SessionTimerEngine(clock, new InMemoryTimerData().OpenStore(), new NullListener());
        await engine.StartAsync("t", TimeSpan.FromDays(7), SessionTimerProtection.Normal);

        Assert.Equal(SessionTimerCommandResult.InvalidDuration, await engine.ExtendAsync("t", TimeSpan.MaxValue, confirmed: true));
        Assert.Equal(SessionTimerCommandResult.InvalidDuration, await engine.ShortenAsync("t", TimeSpan.MaxValue, earlyExitCheckPassed: true));
        Assert.Equal(SessionTimerCommandResult.InvalidDuration, await engine.StartAsync("u", TimeSpan.MaxValue, SessionTimerProtection.Normal));
        Assert.Equal(SessionTimerCommandResult.InvalidDuration, await engine.StartAsync("v", TimeSpan.MinValue, SessionTimerProtection.Normal));
        Assert.Equal(TimeSpan.FromDays(7), (await engine.GetStatusAsync("t")).Remaining);
    }

    [Fact]
    public async Task ExpiryListenerFailure_IsReportedAgainOnNextTick()
    {
        var clock = new FakeProtectedClock("boot-1", TimeSpan.Zero, DateTimeOffset.UnixEpoch);
        var listener = new FailOnceListener();
        var engine = new SessionTimerEngine(clock, new InMemoryTimerData().OpenStore(), listener);
        await engine.StartAsync("t", TimeSpan.FromMinutes(1), SessionTimerProtection.Normal);
        clock.Advance(TimeSpan.FromMinutes(2));

        await Assert.ThrowsAsync<InvalidOperationException>(() => engine.TickAsync());
        await engine.TickAsync();
        await engine.TickAsync();

        Assert.Equal(2, listener.Calls);
        Assert.True((await engine.GetStatusAsync("t")).ExpiryReported);
    }

    [Fact]
    public void ReadingFlags_RequireDeclaredSources()
    {
        var reading = new ProtectedTimeReading(ProtectedTimeSources.WallClock, "ignored", TimeSpan.FromHours(1), DateTimeOffset.UnixEpoch);

        Assert.False(reading.HasBootId);
        Assert.False(reading.HasTrustedWallClock);
    }

    [Fact]
    public async Task ClockWithoutMonotonicSource_RetainsRemainingTime()
    {
        var clock = new MonotonicLessClock();
        var engine = new SessionTimerEngine(clock, new InMemoryTimerData().OpenStore(), new NullListener());
        await engine.StartAsync("t", TimeSpan.FromHours(1), SessionTimerProtection.Strict);
        clock.Wall += TimeSpan.FromDays(1);

        await engine.TickAsync();

        var status = await engine.GetStatusAsync("t");
        Assert.Equal(TimeSpan.FromHours(1), status.Remaining);
        Assert.True(status.ElapsedUnverified);
    }

    private sealed class NullListener : ISessionTimerExpiryListener
    {
        public Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FailOnceListener : ISessionTimerExpiryListener
    {
        public int Calls { get; private set; }

        public Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Calls == 1 ? throw new InvalidOperationException("Simulated failure") : Task.CompletedTask;
        }
    }

    private sealed class MonotonicLessClock : IProtectedClock
    {
        public DateTimeOffset Wall { get; set; } = DateTimeOffset.UnixEpoch;

        public ProtectedTimeReading Read() => new(ProtectedTimeSources.WallClock, null, TimeSpan.Zero, Wall);
    }
}
