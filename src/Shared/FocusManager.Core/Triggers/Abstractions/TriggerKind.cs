namespace FocusManager.Core.Triggers.Abstractions;

/// <summary>
/// The way a session was started. Matches <c>ActiveLocalSession.triggerKind</c> in the profile data model.
/// </summary>
public enum TriggerKind
{
    Manual,
    Schedule,
    NetworkOrLocation,
    TimeLimit,
    LaunchLimit,
    AutoStart
}

public static class TriggerKindOrder
{
    /// <summary>
    /// The fixed priority used to pick the kind recorded on a session when several reasons start it together
    /// (lower comes first): manual, schedule, network or location, limits, then automatic start.
    /// </summary>
    public static int Priority(TriggerKind kind) => kind switch
    {
        TriggerKind.Manual => 0,
        TriggerKind.Schedule => 1,
        TriggerKind.NetworkOrLocation => 2,
        TriggerKind.TimeLimit => 3,
        TriggerKind.LaunchLimit => 4,
        TriggerKind.AutoStart => 5,
        _ => int.MaxValue
    };
}
