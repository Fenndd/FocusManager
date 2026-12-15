using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Timers;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Timers;

/// <summary>
/// Regression tests from the independent T088 review (2026-12-15): expiry listeners may call back into
/// the engine, and extreme clock values must expire a timer instead of throwing.
/// </summary>
public sealed class SessionTimerEngineReentrancyTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly DateTimeOffset Origin = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Listener_RemovingTheTimer_DoesNotDeadlockAndTheTimerStaysAbsent()
    {
        var harness = new Harness();
        harness.Listener.OnExpired = (id, ct) => harness.Engine.RemoveAsync(id, ct);
        await harness.StartExpiredTimerAsync("a");

        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.Equal(SessionTimerStatusKind.NotFound, (await harness.Engine.GetStatusAsync("a")).Kind);
        Assert.False(harness.Data.Rows.ContainsKey("a"));

        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.False(harness.Data.Rows.ContainsKey("a"));
        Assert.Equal(1, harness.Listener.Count("a"));
    }

    [Fact]
    public async Task Listener_QueryingStatus_DoesNotDeadlockAndExpiryIsMarkedReportedAfterwards()
    {
        var harness = new Harness();
        SessionTimerStatus? seen = null;
        harness.Listener.OnExpired = async (id, ct) => seen = await harness.Engine.GetStatusAsync(id, ct);
        await harness.StartExpiredTimerAsync("a");

        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.NotNull(seen);
        Assert.Equal(SessionTimerStatusKind.Expired, seen.Kind);
        Assert.False(seen.ExpiryReported);
        Assert.True((await harness.Engine.GetStatusAsync("a")).ExpiryReported);

        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.Equal(1, harness.Listener.Count("a"));
    }

    [Fact]
    public async Task Listener_RemovingOneTimerLeavesOtherExpiredTimersReported()
    {
        var harness = new Harness();
        harness.Listener.OnExpired = (id, ct) => id == "a" ? harness.Engine.RemoveAsync(id, ct) : Task.CompletedTask;
        await harness.StartExpiredTimerAsync("a", "b");

        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.False(harness.Data.Rows.ContainsKey("a"));
        Assert.True((await harness.Engine.GetStatusAsync("b")).ExpiryReported);
        Assert.Equal(1, harness.Listener.Count("a"));
        Assert.Equal(1, harness.Listener.Count("b"));
    }

    [Fact]
    public async Task OverlappingTick_WhileAReportIsInProgress_CompletesAndDoesNotReportTwice()
    {
        var harness = new Harness();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Listener.OnExpired = async (_, ct) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(ct);
        };
        await harness.StartExpiredTimerAsync("a");

        var first = harness.Engine.TickAsync();
        await entered.Task.WaitAsync(Timeout);

        await harness.Engine.TickAsync().WaitAsync(Timeout);
        Assert.Equal(1, harness.Listener.Count("a"));

        release.SetResult();
        await first.WaitAsync(Timeout);

        Assert.True((await harness.Engine.GetStatusAsync("a")).ExpiryReported);
        Assert.Equal(1, harness.Listener.Count("a"));
    }

    [Fact]
    public async Task ListenerFailure_LeavesExpiryUnreportedAndTheNextTickReportsAgain()
    {
        var harness = new Harness();
        var fail = true;
        harness.Listener.OnExpired = (_, _) => fail ? throw new InvalidOperationException("listener failed") : Task.CompletedTask;
        await harness.StartExpiredTimerAsync("a");

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Engine.TickAsync().WaitAsync(Timeout));
        Assert.False((await harness.Engine.GetStatusAsync("a")).ExpiryReported);

        fail = false;
        await harness.Engine.TickAsync().WaitAsync(Timeout);

        Assert.True((await harness.Engine.GetStatusAsync("a")).ExpiryReported);
        Assert.Equal(2, harness.Listener.Count("a"));
    }

    [Fact]
    public async Task ExtremeMonotonicDelta_InTheSameBoot_ExpiresTheTimerWithoutOverflow()
    {
        var harness = new Harness(trusted: true);
        await harness.Engine.StartAsync("a", TimeSpan.FromMinutes(30), SessionTimerProtection.Normal);
        harness.Clock.Advance(TimeSpan.FromMinutes(10));
        await harness.Engine.TickAsync().WaitAsync(Timeout);

        // After a reboot the monotonic reading restarts at zero while 10 minutes stay consumed, so a
        // later extreme reading in the same boot would make Consumed + credit overflow.
        harness.Clock.Reboot(TimeSpan.Zero, TimeSpan.Zero);
        var restarted = new SessionTimerEngine(harness.Clock, harness.Data.OpenStore(), harness.Listener);
        await restarted.TickAsync().WaitAsync(Timeout);
        Assert.Equal(TimeSpan.FromMinutes(20), (await restarted.GetStatusAsync("a")).Remaining);

        harness.Clock.JumpMonotonic(TimeSpan.MaxValue - harness.Clock.Monotonic);
        Assert.Equal(TimeSpan.MaxValue, harness.Clock.Monotonic);

        var status = await restarted.GetStatusAsync("a");
        Assert.Equal(SessionTimerStatusKind.Expired, status.Kind);
        Assert.Equal(TimeSpan.Zero, status.Remaining);

        await restarted.TickAsync().WaitAsync(Timeout);

        Assert.Equal(1, harness.Listener.Count("a"));
        Assert.True((await restarted.GetStatusAsync("a")).ExpiryReported);
    }

    [Fact]
    public async Task ExtremeTrustedWallClockDowntime_AcrossReboot_ExpiresTheTimerWithoutOverflow()
    {
        var harness = new Harness(trusted: true);
        await harness.Engine.StartAsync("a", TimeSpan.FromDays(7), SessionTimerProtection.Normal);
        harness.Clock.Advance(TimeSpan.FromDays(3));
        await harness.Engine.TickAsync().WaitAsync(Timeout);

        // About 7000 years of trusted downtime, which still fits the wall clock type.
        harness.Clock.Reboot(TimeSpan.FromDays(365_000 * 7), TimeSpan.Zero);

        // A reboot ends the process, so a new engine reads the saved state.
        var restarted = new SessionTimerEngine(harness.Clock, harness.Data.OpenStore(), harness.Listener);
        Assert.Equal(SessionTimerStatusKind.Expired, (await restarted.GetStatusAsync("a")).Kind);
    }

    private sealed class Harness
    {
        public Harness(bool trusted = false)
        {
            Clock = new FakeProtectedClock("boot-1", TimeSpan.FromSeconds(100), Origin, trusted);
            Data = new InMemoryTimerData();
            Listener = new CallbackListener();
            Engine = new SessionTimerEngine(Clock, Data.OpenStore(), Listener);
        }

        public FakeProtectedClock Clock { get; }

        public InMemoryTimerData Data { get; }

        public CallbackListener Listener { get; }

        public SessionTimerEngine Engine { get; }

        public async Task StartExpiredTimerAsync(params string[] timerIds)
        {
            foreach (var timerId in timerIds)
            {
                Assert.Equal(
                    SessionTimerCommandResult.Started,
                    await Engine.StartAsync(timerId, TimeSpan.FromMinutes(1), SessionTimerProtection.Normal));
            }

            Clock.Advance(TimeSpan.FromMinutes(2));
        }
    }

    private sealed class CallbackListener : ISessionTimerExpiryListener
    {
        private readonly List<string> _reports = [];

        public Func<string, CancellationToken, Task>? OnExpired { get; set; }

        public int Count(string timerId)
        {
            lock (_reports)
            {
                return _reports.Count(x => x == timerId);
            }
        }

        public async Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default)
        {
            lock (_reports)
            {
                _reports.Add(timerId);
            }

            if (OnExpired is not null)
            {
                await OnExpired(timerId, cancellationToken);
            }
        }
    }
}
