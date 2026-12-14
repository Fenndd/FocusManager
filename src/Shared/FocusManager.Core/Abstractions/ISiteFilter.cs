using FocusManager.Core.Models;

namespace FocusManager.Core.Abstractions;

public interface ISiteFilter
{
    Task ApplyAsync(string targetKey, WhitelistConfig config, CancellationToken cancellationToken = default);

    Task ClearAsync(string targetKey, CancellationToken cancellationToken = default);
}
