using FocusManager.Core.Models;
using FocusManager.Core.Time;
using FocusManager.Core.Triggers.Abstractions;

namespace FocusManager.Core.Triggers.Schedule;

/// <summary>Information about the session window that is currently running.</summary>
/// <param name="Key">The occurrence identity.</param>
/// <param name="Remaining">Protected time left, or <see langword="null"/> for an occurrence that never closes.</param>
/// <param name="ElapsedUnverified">Some elapsed time could not be verified and was not counted.</param>
public sealed record ScheduleRunInfo(string Key, TimeSpan? Remaining, bool ElapsedUnverified);

/// <summary>
/// The schedule source of one profile (TRG-002). It reads the device time zone and the wall clock to decide
/// when an occurrence opens and then keeps the remaining duration of that occurrence as protected time, so
/// later changes of the wall clock, daylight saving or the device zone do not change it (PROT-010, C3, C3.1).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>An occurrence is entered only while it is open; if the start was missed, it starts late with the part
/// that remains (C4). An occurrence that already ran is not started again, even if the clock is set back into it.</item>
/// <item>The run is kept in memory. After a restart the source starts a fresh run for the part of the
/// occurrence that is still open at that time; persisting a run across a restart is the host's task.</item>
/// <item>The instance is safe to call from several threads.</item>
/// </list>
/// </remarks>
public sealed class ScheduleActivationSource : IActivationSource
{
    private const int RememberedRuns = 32;

    private readonly IReadOnlyList<ScheduleWindow> _windows;
    private readonly IProtectedClock _clock;
    private readonly ITimeZoneProvider _zones;
    private readonly object _lock = new();
    private readonly Queue<string> _completed = new();
    private Run? _run;

    public ScheduleActivationSource(string sourceId, StoredProfile profile, IProtectedClock clock, ITimeZoneProvider zones)
        : this(sourceId, (profile ?? throw new ArgumentNullException(nameof(profile))).ProfileId, ScheduleProfileReader.Read(profile), clock, zones)
    {
    }

    public ScheduleActivationSource(
        string sourceId,
        string profileId,
        IReadOnlyList<ScheduleWindow> windows,
        IProtectedClock clock,
        ITimeZoneProvider zones)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceId);
        ArgumentException.ThrowIfNullOrEmpty(profileId);
        SourceId = sourceId;
        ProfileId = profileId;
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _zones = zones ?? throw new ArgumentNullException(nameof(zones));
    }

    public string SourceId { get; }

    public TriggerKind Kind => TriggerKind.Schedule;

    public string ProfileId { get; }

    /// <summary>The run in progress, or <see langword="null"/>. Reflects the state at the last evaluation.</summary>
    public ScheduleRunInfo? CurrentRun
    {
        get
        {
            lock (_lock)
            {
                return _run is null ? null : Describe(_run);
            }
        }
    }

    public ActivationReport Evaluate()
    {
        lock (_lock)
        {
            var reading = _clock.Read();

            if (_run is { Countdown: { } countdown } finished)
            {
                countdown.Update(reading);
                if (countdown.IsExpired)
                {
                    Remember(finished.Key);
                    _run = null;
                }
            }

            if (_run is not null)
            {
                return Active(_run);
            }

            // Opening an occurrence needs a wall observation. An existing run above uses monotonic time only.
            if (!reading.Sources.HasFlag(ProtectedTimeSources.WallClock))
            {
                return Report(ActivationState.Unavailable, ActivationReasonCode.Unspecified);
            }

            var snapshot = ScheduleEvaluator.Evaluate(_windows, reading.WallClockUtc, _zones.Current);
            if (snapshot.Current is not { } occurrence)
            {
                return Report(ActivationState.Inactive, ActivationReasonCode.ScheduleClosed);
            }

            if (_completed.Contains(occurrence.Key))
            {
                return Report(ActivationState.Inactive, ActivationReasonCode.ScheduleAlreadyRan, occurrence.Key);
            }

            // The remaining wall-clock length of the open occurrence becomes protected time from now on (PROT-010).
            var countdownStart = occurrence.EndUtc is { } end
                ? new ProtectedCountdown(end - reading.WallClockUtc, reading)
                : null;
            _run = new Run(occurrence.Key, countdownStart);
            return Active(_run);
        }
    }

    private ActivationReport Active(Run run)
    {
        return Report(ActivationState.Active, ActivationReasonCode.ScheduleWindowOpen, run.Key, run.Countdown?.Remaining);
    }

    private ActivationReport Report(
        ActivationState state,
        ActivationReasonCode reason,
        string? occurrence = null,
        TimeSpan? remaining = null) =>
        new(SourceId, TriggerKind.Schedule, ProfileId, state, reason, occurrence, remaining);

    private static ScheduleRunInfo Describe(Run run) =>
        new(run.Key, run.Countdown?.Remaining, run.Countdown?.ElapsedUnverified ?? false);

    private void Remember(string key)
    {
        _completed.Enqueue(key);
        while (_completed.Count > RememberedRuns)
        {
            _completed.Dequeue();
        }
    }

    private sealed record Run(string Key, ProtectedCountdown? Countdown);
}
