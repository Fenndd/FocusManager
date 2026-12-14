namespace FocusManager.Core.Abstractions;

public sealed record AppLaunchedEvent(int ProcessId, string ExecutablePath);

public interface IAppLaunchMonitor
{
    event EventHandler<AppLaunchedEvent>? AppLaunched;

    void Start();

    void Stop();
}
