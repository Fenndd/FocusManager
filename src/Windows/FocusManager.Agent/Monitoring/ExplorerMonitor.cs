using FocusManager.Core.Abstractions;
using FocusManager.Platform.Windows;

namespace FocusManager.Agent.Monitoring;

public sealed class ExplorerMonitor : IFolderMonitor
{
    private readonly ExplorerInterop _explorerInterop;

    public ExplorerMonitor(ExplorerInterop explorerInterop)
    {
        _explorerInterop = explorerInterop;
        _explorerInterop.FolderOpened += OnFolderOpened;
    }

    public event EventHandler<FolderOpenedEventArgs>? FolderOpened;

    event EventHandler<FolderOpenedEvent>? IFolderMonitor.FolderOpened
    {
        add => _sharedFolderOpened += value;
        remove => _sharedFolderOpened -= value;
    }

    private event EventHandler<FolderOpenedEvent>? _sharedFolderOpened;

    public void Start()
    {
        _explorerInterop.StartMonitoring();
    }

    public void Stop()
    {
        _explorerInterop.StopMonitoring();
    }

    private void OnFolderOpened(object? sender, FolderOpenedEventArgs args)
    {
        FolderOpened?.Invoke(this, args);
        _sharedFolderOpened?.Invoke(
            this,
            new FolderOpenedEvent(
                ExplorerTargetKey.Format(args.WindowHandle, args.ShellWindowIndex),
                args.FolderPath));
    }
}
