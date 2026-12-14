using FocusManager.Core.Models;

namespace FocusManager.Core.Abstractions;

public interface IAppBlocker
{
    Task EnforceAsync(
        AppLaunchedEvent appLaunch,
        WhitelistConfig config,
        IReadOnlySet<int>? exemptProcessIds = null,
        CancellationToken cancellationToken = default);
}
