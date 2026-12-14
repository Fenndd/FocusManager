using FocusManager.Core.Models;

namespace FocusManager.Core.Abstractions;

public interface IFolderBlocker
{
    Task EnforceAsync(
        string targetKey,
        string folderPath,
        WhitelistConfig config,
        CancellationToken cancellationToken = default);
}
