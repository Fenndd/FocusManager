namespace FocusManager.Core.Triggers.Limits;

/// <summary>A device-local, canonical app or website identity. Hosts normalize identifiers at their boundary.</summary>
public sealed record LimitTarget(LimitTargetKind Kind, string Id)
{
    public static LimitTarget App(string id) => new(LimitTargetKind.App, id);

    public bool IsValid => Kind is LimitTargetKind.App or LimitTargetKind.Website
        && !string.IsNullOrWhiteSpace(Id) && Id.Length <= 255 && !Id.Any(char.IsControl);
}

/// <summary>One nonempty half-open span of protected monotonic time, already attributed to a device date.</summary>
public sealed record TargetUsageSpan(DateOnly DeviceDate, string BootId, long StartTicks, long EndTicks)
{
    public bool IsValid => !string.IsNullOrWhiteSpace(BootId) && BootId.Length <= 128
        && !BootId.Any(char.IsControl) && StartTicks >= 0 && EndTicks > StartTicks;
}

public sealed record TargetUsageRead(LimitRowStatus Status, IReadOnlyList<TargetUsageSpan> Spans)
{
    public static TargetUsageRead Missing { get; } = new(LimitRowStatus.Missing, []);
}

public sealed record TargetLaunchCounts(long Launches, long DeniedAttempts)
{
    public static TargetLaunchCounts Empty { get; } = new(0, 0);
}

public sealed record TargetLaunchRead(LimitRowStatus Status, TargetLaunchCounts Counts)
{
    public static TargetLaunchRead Missing { get; } = new(LimitRowStatus.Missing, TargetLaunchCounts.Empty);
}

/// <summary>The durable decision for one opaque deliberate-attempt ID, used only to deduplicate redelivery.</summary>
public sealed record LaunchReceipt(Guid EventId, LimitTarget Target, DateOnly DeviceDate, LaunchOutcome Outcome);

public sealed record LaunchReceiptRead(LimitRowStatus Status, LaunchReceipt? Receipt)
{
    public static LaunchReceiptRead Missing { get; } = new(LimitRowStatus.Missing, null);
}

/// <summary>
/// Old launch counts are usable only when the legacy target's attribution is unambiguous. Other old counts
/// remain in the legacy rows; never duplicate a pooled group value across separate targets.
/// </summary>
public sealed record LegacyLaunchRead(LimitRowStatus Status, TargetLaunchCounts Counts, IReadOnlySet<string> LimitIds)
{
    public static LegacyLaunchRead Missing { get; } = new(LimitRowStatus.Missing, TargetLaunchCounts.Empty, new HashSet<string>());
}

public interface ITargetLimitLedgerTransaction
{
    TargetUsageRead ReadTargetUsage(LimitTarget target, DateOnly date);
    TargetUsageRead ReadTouches(LimitTarget target, string bootId, long startTicks, long endTicks);
    void UpdateTargetUsage(LimitTarget target, IReadOnlyList<TargetUsageSpan> before, IReadOnlyList<TargetUsageSpan> after);

    TargetLaunchRead ReadTargetLaunches(LimitTarget target, DateOnly date);
    void WriteTargetLaunches(LimitTarget target, DateOnly date, TargetLaunchCounts counts);
    LaunchReceiptRead ReadLaunchReceipt(Guid eventId);
    void WriteLaunchReceipt(LaunchReceipt receipt);
    LegacyLaunchRead ReadLegacyLaunches(LimitTarget target, DateOnly date);
}
