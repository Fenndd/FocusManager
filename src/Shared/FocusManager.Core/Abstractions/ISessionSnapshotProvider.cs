namespace FocusManager.Core.Abstractions;

public sealed record CapturedSessionSnapshot(
    IReadOnlySet<int> ExistingProcessIds,
    IReadOnlyDictionary<string, string> ExistingFolderPathsByTargetKey,
    DateTimeOffset CapturedAtUtc)
{
    public IReadOnlySet<string> ExistingFolderTargetKeys =>
        new HashSet<string>(ExistingFolderPathsByTargetKey.Keys, StringComparer.Ordinal);
}

public interface ISessionSnapshotProvider
{
    Task<CapturedSessionSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default);
}
