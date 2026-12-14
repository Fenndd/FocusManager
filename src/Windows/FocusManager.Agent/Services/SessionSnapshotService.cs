using System.Diagnostics;
using FocusManager.Agent.Monitoring;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Platform.Windows;

namespace FocusManager.Agent.Services;

public sealed class SessionSnapshotService : ISessionSnapshotProvider
{
    private readonly ExplorerInterop? _explorerInterop;

    public SessionSnapshotService(ExplorerInterop? explorerInterop = null)
    {
        _explorerInterop = explorerInterop;
    }

    public async Task<CapturedSessionSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await CaptureAsync(cancellationToken);
        var existingFolderPathsByTargetKey = new Dictionary<string, string>(StringComparer.Ordinal);

        if (_explorerInterop is not null)
        {
            foreach (var folder in _explorerInterop.CaptureOpenFolders())
            {
                existingFolderPathsByTargetKey[ExplorerTargetKey.Format(folder.WindowHandle, folder.ShellWindowIndex)] = folder.FolderPath;
            }
        }

        return new CapturedSessionSnapshot(
            snapshot.ExistingProcessIds,
            existingFolderPathsByTargetKey,
            snapshot.CapturedAtUtc);
    }

    public Task<SessionSnapshot> CaptureAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var existingProcessIds = new HashSet<int>();

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                existingProcessIds.Add(process.Id);
            }
            finally
            {
                process.Dispose();
            }
        }

        return Task.FromResult(new SessionSnapshot
        {
            ExistingProcessIds = existingProcessIds,
            CapturedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
