using FocusManager.Core.Abstractions;
using FocusManager.Platform.Windows;

namespace FocusManager.Agent.Monitoring;

public sealed class ProcessStartMonitor : IAppLaunchMonitor
{
    private readonly WmiProcessWatcher _watcher;

    public ProcessStartMonitor(WmiProcessWatcher watcher)
    {
        _watcher = watcher;
        _watcher.ProcessStarted += OnWatcherProcessStarted;
    }

    public event EventHandler<ProcessStartedEventArgs>? ProcessStarted;

    public event EventHandler<AppLaunchedEvent>? AppLaunched;

    public void Start()
    {
        _watcher.Start();
    }

    public void Stop()
    {
        _watcher.Stop();
    }

    private void OnWatcherProcessStarted(object? sender, ProcessStartedEventArgs args)
    {
        ProcessStarted?.Invoke(this, args);
        AppLaunched?.Invoke(this, new AppLaunchedEvent(args.ProcessId, args.ExecutablePath));
    }
}
