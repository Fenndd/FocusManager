namespace FocusManager.Core.Abstractions;

public sealed record FolderOpenedEvent(string TargetKey, string FolderPath);

public interface IFolderMonitor
{
    event EventHandler<FolderOpenedEvent>? FolderOpened;

    void Start();

    void Stop();
}
