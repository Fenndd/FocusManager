namespace FocusManager.Core.Abstractions;

public sealed record CapturedSessionSnapshot(
    IReadOnlySet<int> ExistingProcessIds,
    DateTimeOffset CapturedAtUtc);

public interface ISessionSnapshotProvider
{
    Task<CapturedSessionSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default);
}
