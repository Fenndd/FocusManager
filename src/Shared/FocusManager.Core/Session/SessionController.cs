using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;

namespace FocusManager.Core.Session;

public enum SessionDiagnosticLevel
{
    Information,
    Warning,
    Error
}

public sealed record SessionDiagnosticEvent(
    SessionDiagnosticLevel Level,
    string Message,
    Exception? Exception = null);

public interface ISiteRestrictedAppPolicy
{
    bool ShouldBlockDuringSiteRestriction(string executablePath);
}

public sealed class SessionController : IDisposable
{
    public const string DefaultTargetKey = "default";

    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _transitionLock = new(1, 1);

    private readonly IWhitelistStore _whitelistStore;
    private readonly RuleEvaluator _ruleEvaluator;
    private readonly IAppLaunchMonitor _appLaunchMonitor;
    private readonly IAppBlocker _appBlocker;
    private readonly ISiteFilter _siteFilter;
    private readonly IFolderMonitor _folderMonitor;
    private readonly IFolderBlocker _folderBlocker;
    private readonly ISessionSnapshotProvider _snapshotProvider;

    private bool _isStudyModeEnabled;
    private HashSet<int> _snapshotProcessIds = [];
    private Dictionary<string, string> _snapshotFolderPathsByTargetKey = new(StringComparer.Ordinal);
    private bool _eventsSubscribed;
    private bool _disposed;

    public SessionController(
        IWhitelistStore whitelistStore,
        RuleEvaluator ruleEvaluator,
        IAppLaunchMonitor appLaunchMonitor,
        IAppBlocker appBlocker,
        ISiteFilter siteFilter,
        IFolderMonitor folderMonitor,
        IFolderBlocker folderBlocker,
        ISessionSnapshotProvider snapshotProvider,
        string targetKey = DefaultTargetKey)
    {
        ArgumentNullException.ThrowIfNull(whitelistStore);
        ArgumentNullException.ThrowIfNull(ruleEvaluator);
        ArgumentNullException.ThrowIfNull(appLaunchMonitor);
        ArgumentNullException.ThrowIfNull(appBlocker);
        ArgumentNullException.ThrowIfNull(siteFilter);
        ArgumentNullException.ThrowIfNull(folderMonitor);
        ArgumentNullException.ThrowIfNull(folderBlocker);
        ArgumentNullException.ThrowIfNull(snapshotProvider);

        if (string.IsNullOrWhiteSpace(targetKey))
        {
            throw new ArgumentException("Target key must not be empty or whitespace.", nameof(targetKey));
        }

        _whitelistStore = whitelistStore;
        _ruleEvaluator = ruleEvaluator;
        _appLaunchMonitor = appLaunchMonitor;
        _appBlocker = appBlocker;
        _siteFilter = siteFilter;
        _folderMonitor = folderMonitor;
        _folderBlocker = folderBlocker;
        _snapshotProvider = snapshotProvider;
        TargetKey = targetKey;

        _appLaunchMonitor.AppLaunched += OnAppLaunched;
        _folderMonitor.FolderOpened += OnFolderOpened;
        _eventsSubscribed = true;
    }

    public string TargetKey { get; }

    public bool IsStudyModeEnabled
    {
        get
        {
            lock (_stateLock)
            {
                return _isStudyModeEnabled;
            }
        }
    }

    public event EventHandler<bool>? StudyModeStateChanged;

    public event EventHandler<SessionDiagnosticEvent>? DiagnosticOccurred;

    public async Task<bool> StartAsync(CancellationToken cancellationToken = default)
    {
        await _transitionLock.WaitAsync(cancellationToken);
        try
        {
            var persistedStudyModeEnabled = await _whitelistStore.IsStudyModeEnabledAsync(cancellationToken);

            if (persistedStudyModeEnabled)
            {
                await EnableStudyModeCoreAsync(cancellationToken);
            }
            else
            {
                DisableStudyModeInMemory();
                _appLaunchMonitor.Stop();
                _folderMonitor.Stop();
                await _siteFilter.ClearAsync(TargetKey, cancellationToken);
            }

            var currentState = IsStudyModeEnabled;
            StudyModeStateChanged?.Invoke(this, currentState);
            return currentState;
        }
        finally
        {
            _transitionLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _transitionLock.WaitAsync(cancellationToken);
        try
        {
            UnsubscribeMonitorEvents();
            _appLaunchMonitor.Stop();
            _folderMonitor.Stop();
        }
        finally
        {
            _transitionLock.Release();
        }
    }

    public async Task SetStudyModeAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        await _transitionLock.WaitAsync(cancellationToken);
        try
        {
            await _whitelistStore.SetStudyModeEnabledAsync(enabled, cancellationToken);

            if (enabled)
            {
                await EnableStudyModeCoreAsync(cancellationToken);
            }
            else
            {
                await DisableStudyModeCoreAsync(cancellationToken);
            }

            StudyModeStateChanged?.Invoke(this, IsStudyModeEnabled);
        }
        finally
        {
            _transitionLock.Release();
        }
    }

    public Task<WhitelistConfig> GetWhitelistAsync(CancellationToken cancellationToken = default)
    {
        return _whitelistStore.LoadAsync(cancellationToken);
    }

    public async Task SaveWhitelistAsync(WhitelistConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        await _transitionLock.WaitAsync(cancellationToken);
        try
        {
            await _whitelistStore.SaveAsync(config, cancellationToken);

            if (IsStudyModeEnabled)
            {
                await _siteFilter.ApplyAsync(TargetKey, config, cancellationToken);
            }
        }
        finally
        {
            _transitionLock.Release();
        }
    }

    public async Task HandleAppLaunchedAsync(AppLaunchedEvent appLaunch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(appLaunch);

        if (!IsStudyModeEnabled)
        {
            return;
        }

        var snapshotProcessIds = GetSnapshotProcessIds();
        if (snapshotProcessIds.Contains(appLaunch.ProcessId))
        {
            return;
        }

        var config = await _whitelistStore.LoadAsync(cancellationToken);
        var decision = _ruleEvaluator.EvaluateApplicationStart(appLaunch.ExecutablePath, config);
        var hasActiveSiteRestrictions = config.AllowedSites.Any(site => !string.IsNullOrWhiteSpace(site.HostPattern));
        var forceSiteRestrictedBlock = hasActiveSiteRestrictions
            && _appBlocker is ISiteRestrictedAppPolicy siteRestrictedPolicy
            && siteRestrictedPolicy.ShouldBlockDuringSiteRestriction(appLaunch.ExecutablePath);

        if (decision.IsAllowed && !forceSiteRestrictedBlock)
        {
            return;
        }

        await _appBlocker.EnforceAsync(appLaunch, config, snapshotProcessIds, cancellationToken);
    }

    public async Task HandleFolderOpenedAsync(FolderOpenedEvent folderOpened, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folderOpened);

        if (!IsStudyModeEnabled)
        {
            return;
        }

        if (ConsumeInitialSnapshotFolderEvent(folderOpened))
        {
            return;
        }

        var config = await _whitelistStore.LoadAsync(cancellationToken);
        var decision = _ruleEvaluator.EvaluateFolderOpen(folderOpened.FolderPath, config);
        if (decision.IsAllowed)
        {
            return;
        }

        await _folderBlocker.EnforceAsync(folderOpened.TargetKey, folderOpened.FolderPath, config, cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnsubscribeMonitorEvents();
        _transitionLock.Dispose();
    }

    private async Task EnableStudyModeCoreAsync(CancellationToken cancellationToken)
    {
        if (IsStudyModeEnabled)
        {
            return;
        }

        var snapshot = await _snapshotProvider.CaptureSnapshotAsync(cancellationToken);
        var config = await _whitelistStore.LoadAsync(cancellationToken);

        lock (_stateLock)
        {
            _snapshotProcessIds = new HashSet<int>(snapshot.ExistingProcessIds);
            _snapshotFolderPathsByTargetKey = new Dictionary<string, string>(
                snapshot.ExistingFolderPathsByTargetKey,
                StringComparer.Ordinal);
            _isStudyModeEnabled = true;
        }

        var appMonitorStarted = false;
        var folderMonitorStarted = false;

        try
        {
            _appLaunchMonitor.Start();
            appMonitorStarted = true;
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                SessionDiagnosticLevel.Warning,
                $"App launch monitoring is unavailable: {ex.Message}. Study mode will continue without app-launch blocking.",
                ex);
        }

        try
        {
            _folderMonitor.Start();
            folderMonitorStarted = true;
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                SessionDiagnosticLevel.Warning,
                $"Folder monitoring is unavailable: {ex.Message}. Study mode will continue without folder blocking.",
                ex);
        }

        await _siteFilter.ApplyAsync(TargetKey, config, cancellationToken);

        EmitDiagnostic(
            SessionDiagnosticLevel.Information,
            $"Study mode enabled. Snapshot captured at {snapshot.CapturedAtUtc:O} with {snapshot.ExistingProcessIds.Count} active processes and {snapshot.ExistingFolderPathsByTargetKey.Count} open folder targets. AppMonitorStarted={appMonitorStarted}, FolderMonitorStarted={folderMonitorStarted}.");
    }

    private async Task DisableStudyModeCoreAsync(CancellationToken cancellationToken)
    {
        _appLaunchMonitor.Stop();
        _folderMonitor.Stop();

        await _siteFilter.ClearAsync(TargetKey, cancellationToken);

        DisableStudyModeInMemory();
        EmitDiagnostic(SessionDiagnosticLevel.Information, "Study mode disabled.");
    }

    private void DisableStudyModeInMemory()
    {
        lock (_stateLock)
        {
            _isStudyModeEnabled = false;
            _snapshotProcessIds = [];
            _snapshotFolderPathsByTargetKey = new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private HashSet<int> GetSnapshotProcessIds()
    {
        lock (_stateLock)
        {
            return _snapshotProcessIds;
        }
    }

    private bool ConsumeInitialSnapshotFolderEvent(FolderOpenedEvent folderOpened)
    {
        if (string.IsNullOrEmpty(folderOpened.TargetKey))
        {
            return false;
        }

        string initialFolderPath;
        lock (_stateLock)
        {
            if (!_snapshotFolderPathsByTargetKey.TryGetValue(folderOpened.TargetKey, out var initialPath) ||
                initialPath is null)
            {
                return false;
            }

            initialFolderPath = initialPath;
            _snapshotFolderPathsByTargetKey.Remove(folderOpened.TargetKey);
        }

        return _ruleEvaluator.AreFolderPathsEquivalent(initialFolderPath, folderOpened.FolderPath);
    }

    private void UnsubscribeMonitorEvents()
    {
        if (!_eventsSubscribed)
        {
            return;
        }

        _appLaunchMonitor.AppLaunched -= OnAppLaunched;
        _folderMonitor.FolderOpened -= OnFolderOpened;
        _eventsSubscribed = false;
    }

    private async void OnAppLaunched(object? sender, AppLaunchedEvent args)
    {
        try
        {
            await HandleAppLaunchedAsync(args);
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                SessionDiagnosticLevel.Error,
                $"Failed to enforce application rules for PID {args.ProcessId}.",
                ex);
        }
    }

    private async void OnFolderOpened(object? sender, FolderOpenedEvent args)
    {
        try
        {
            await HandleFolderOpenedAsync(args);
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                SessionDiagnosticLevel.Error,
                $"Failed to enforce folder rules for path {args.FolderPath}.",
                ex);
        }
    }

    private void EmitDiagnostic(SessionDiagnosticLevel level, string message, Exception? exception = null)
    {
        DiagnosticOccurred?.Invoke(this, new SessionDiagnosticEvent(level, message, exception));
    }
}
