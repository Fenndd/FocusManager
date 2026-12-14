using System.Text.Json;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Timers;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Timers;

/// <summary>Storage used by <see cref="TimerVectorRunner"/>; one store instance stands for one process.</summary>
internal interface ITimerVectorHost
{
    ISessionTimerStore OpenStore();

    void CloseStore(ISessionTimerStore store);

    void CorruptRow(string timerId);

    void MarkRowNewerVersion(string timerId);

    void DeleteRow(string timerId);
}

/// <summary>
/// Runs <c>test-vectors/trigger-timers.json</c> (T088) against <see cref="SessionTimerEngine"/>. The
/// same file is run with an in-memory store (Core tests) and the SQLite store (Persistence tests).
/// </summary>
internal static class TimerVectorRunner
{
    public static string VectorPath => Path.Combine(AppContext.BaseDirectory, "test-vectors", "trigger-timers.json");

    public static IEnumerable<object[]> CaseIds()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        return document.RootElement.GetProperty("cases").EnumerateArray()
            .Select(c => new object[] { c.GetProperty("id").GetString()! })
            .ToList();
    }

    public static async Task RunAsync(string caseId, ITimerVectorHost host)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(VectorPath));
        var testCase = document.RootElement.GetProperty("cases").EnumerateArray()
            .Single(c => c.GetProperty("id").GetString() == caseId);

        var clockSpec = testCase.GetProperty("clock");
        var bootId = clockSpec.GetProperty("bootId").ValueKind == JsonValueKind.Null ? null : clockSpec.GetProperty("bootId").GetString();
        var clock = new FakeProtectedClock(
            bootId,
            Seconds(clockSpec, "monotonicSeconds"),
            DateTimeOffset.Parse(clockSpec.GetProperty("wallClockUtc").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            clockSpec.TryGetProperty("wallClockTrusted", out var trusted) && trusted.GetBoolean());

        var listener = new RecordingListener();
        ISessionTimerStore? store = host.OpenStore();
        var engine = new SessionTimerEngine(clock, store, listener);
        var index = 0;

        try
        {
            foreach (var step in testCase.GetProperty("steps").EnumerateArray())
            {
                var where = $"{caseId} step {index++} ({step.GetProperty("op").GetString()})";
                switch (step.GetProperty("op").GetString())
                {
                    case "advance":
                        clock.Advance(Seconds(step, "seconds"));
                        break;
                    case "suspend":
                        clock.Suspend(Seconds(step, "seconds"));
                        break;
                    case "setWallClock":
                        clock.SetWallClock(Seconds(step, "deltaSeconds"));
                        break;
                    case "dstShift":
                        clock.ShiftDaylightSaving(Seconds(step, "deltaSeconds"));
                        break;
                    case "monotonicJump":
                        clock.JumpMonotonic(Seconds(step, "deltaSeconds"));
                        break;
                    case "setWallClockTrusted":
                        clock.WallClockTrusted = step.GetProperty("trusted").GetBoolean();
                        break;
                    case "reboot":
                        // A reboot also ends the process.
                        CloseStore();
                        clock.Reboot(Seconds(step, "downtimeSeconds"), Seconds(step, "monotonicAfterSeconds"));
                        (store, engine) = Open();
                        break;
                    case "stop":
                        CloseStore();
                        break;
                    case "restart":
                        CloseStore();
                        (store, engine) = Open();
                        break;
                    case "start":
                        AssertResult(where, step, await Engine().StartAsync(
                            Timer(step),
                            Seconds(step, "durationSeconds"),
                            Protection(step.GetProperty("protection").GetString()!)));
                        break;
                    case "extend":
                        AssertResult(where, step, await Engine().ExtendAsync(
                            Timer(step), Seconds(step, "seconds"), step.GetProperty("confirmed").GetBoolean()));
                        break;
                    case "shorten":
                        AssertResult(where, step, await Engine().ShortenAsync(
                            Timer(step), Seconds(step, "seconds"), step.GetProperty("earlyExitCheckPassed").GetBoolean()));
                        break;
                    case "pause":
                        AssertResult(where, step, await Engine().PauseAsync(
                            Timer(step), step.GetProperty("earlyExitCheckPassed").GetBoolean()));
                        break;
                    case "resume":
                        AssertResult(where, step, await Engine().ResumeAsync(Timer(step)));
                        break;
                    case "remove":
                        AssertResult(where, step, await Engine().RemoveAsync(Timer(step)));
                        break;
                    case "tick":
                        listener.CurrentTick.Clear();
                        await Engine().TickAsync();
                        var expected = step.GetProperty("reported").EnumerateArray().Select(x => x.GetString()!).ToList();
                        Assert.True(
                            expected.SequenceEqual(listener.CurrentTick),
                            $"{where}: reported [{string.Join(", ", listener.CurrentTick)}], expected [{string.Join(", ", expected)}]");
                        break;
                    case "check":
                        AssertStatus(where, step.GetProperty("expect"), await Engine().GetStatusAsync(Timer(step)));
                        break;
                    case "reportCount":
                        Assert.True(
                            listener.Count(Timer(step)) == step.GetProperty("expect").GetInt32(),
                            $"{where}: {listener.Count(Timer(step))} reports");
                        break;
                    case "storeCorrupt":
                        host.CorruptRow(Timer(step));
                        break;
                    case "storeNewerVersion":
                        host.MarkRowNewerVersion(Timer(step));
                        break;
                    case "storeDelete":
                        host.DeleteRow(Timer(step));
                        break;
                    default:
                        throw new InvalidOperationException($"{where}: unknown op.");
                }
            }
        }
        finally
        {
            CloseStore();
        }

        SessionTimerEngine Engine() => store is null
            ? throw new InvalidOperationException($"{caseId}: the process is stopped.")
            : engine;

        (ISessionTimerStore, SessionTimerEngine) Open()
        {
            var opened = host.OpenStore();
            return (opened, new SessionTimerEngine(clock, opened, listener));
        }

        void CloseStore()
        {
            if (store is not null)
            {
                host.CloseStore(store);
                store = null;
            }
        }
    }

    private static void AssertResult(string where, JsonElement step, SessionTimerCommandResult actual)
    {
        var expected = step.GetProperty("expect").GetString()!;
        Assert.True(string.Equals(expected, actual.ToString(), StringComparison.OrdinalIgnoreCase), $"{where}: got {actual}, expected {expected}");
    }

    private static void AssertStatus(string where, JsonElement expect, SessionTimerStatus status)
    {
        var expectedKind = expect.GetProperty("status").GetString()!;
        Assert.True(
            string.Equals(expectedKind, status.Kind.ToString(), StringComparison.OrdinalIgnoreCase),
            $"{where}: status {status.Kind}, expected {expectedKind}");

        if (expect.TryGetProperty("remainingSeconds", out var remaining))
        {
            Assert.True(
                status.Remaining == TimeSpan.FromSeconds(remaining.GetInt64()),
                $"{where}: remaining {status.Remaining}, expected {remaining.GetInt64()} s");
        }

        if (expect.TryGetProperty("elapsedUnverified", out var unverified))
        {
            Assert.True(status.ElapsedUnverified == unverified.GetBoolean(), $"{where}: elapsedUnverified {status.ElapsedUnverified}");
        }

        if (expect.TryGetProperty("expiryReported", out var reported))
        {
            Assert.True(status.ExpiryReported == reported.GetBoolean(), $"{where}: expiryReported {status.ExpiryReported}");
        }
    }

    private static string Timer(JsonElement step) => step.GetProperty("timer").GetString()!;

    private static TimeSpan Seconds(JsonElement element, string name) => TimeSpan.FromSeconds(element.GetProperty(name).GetInt64());

    private static SessionTimerProtection Protection(string text) => text switch
    {
        "normal" => SessionTimerProtection.Normal,
        "friction" => SessionTimerProtection.Friction,
        "password" => SessionTimerProtection.Password,
        "strict" => SessionTimerProtection.Strict,
        _ => throw new InvalidOperationException($"Unknown protection {text}.")
    };

    private sealed class RecordingListener : ISessionTimerExpiryListener
    {
        private readonly List<string> _all = [];

        public List<string> CurrentTick { get; } = [];

        public int Count(string timerId) => _all.Count(x => x == timerId);

        public Task OnTimerExpiredAsync(string timerId, CancellationToken cancellationToken = default)
        {
            _all.Add(timerId);
            CurrentTick.Add(timerId);
            return Task.CompletedTask;
        }
    }
}
