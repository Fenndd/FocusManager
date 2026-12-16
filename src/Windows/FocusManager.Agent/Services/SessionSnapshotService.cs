using System.Diagnostics;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;

namespace FocusManager.Agent.Services;

public sealed class SessionSnapshotService : ISessionSnapshotProvider
{
    public async Task<CapturedSessionSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await CaptureAsync(cancellationToken);
        return new CapturedSessionSnapshot(snapshot.ExistingProcessIds, snapshot.CapturedAtUtc);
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
