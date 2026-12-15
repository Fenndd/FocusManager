namespace FocusManager.Core.Profiles.Composition;

/// <summary>
/// Application identities that the caller resolved for essential exceptions, as plain sets in the
/// platform's identity form (executable path on desktop, package name on Android). Resolving actual
/// installed identities is platform work (T131, T130 for stored overrides), not part of composition.
/// </summary>
public sealed record EssentialExceptions
{
    public static EssentialExceptions None { get; } = new();

    /// <summary>
    /// Protected System Components (APP-005, L6): never denied in any mode, including when an active
    /// blocklist names them.
    /// </summary>
    public IReadOnlyList<string> ProtectedSystemComponents { get; init; } = [];

    /// <summary>
    /// Enabled ordinary Default Exceptions (APP-007, L6). They supplement every nonempty allowlist
    /// application category and never cancel a block contributed by an active blocklist.
    /// Disabled defaults are simply left out.
    /// </summary>
    public IReadOnlyList<string> EnabledDefaultExceptions { get; init; } = [];
}
