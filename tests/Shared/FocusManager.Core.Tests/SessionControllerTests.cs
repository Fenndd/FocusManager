using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using FocusManager.Core.Session;
using Xunit;

namespace FocusManager.Core.Tests;

public sealed class SessionControllerTests
{
    [Fact]
    public async Task StartAsync_RecoversActiveSession_WhenPersistedStudyModeIsEnabled_SM002()
    {
        var harness = CreateHarness(
            targetKey: "session-1",
            initialStudyModeEnabled: true,
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("Code", @"C:\Apps\Code.exe")],
                AllowedSites = [new AllowedSite("Docs", "learn.microsoft.com")]
            },
            snapshotProcessIds: [100]);

        var isEnabled = await harness.Controller.StartAsync();

        Assert.True(isEnabled);
        Assert.True(harness.Controller.IsStudyModeEnabled);
        Assert.Equal(1, harness.AppMonitor.StartCalls);
        Assert.Equal(1, harness.FolderMonitor.StartCalls);
        Assert.Equal(0, harness.AppMonitor.StopCalls);
        Assert.Equal(0, harness.FolderMonitor.StopCalls);

        var applied = Assert.Single(harness.SiteFilter.AppliedCalls);
        Assert.Equal("session-1", applied.TargetKey);
        Assert.Single(applied.Config.AllowedSites);
        Assert.Empty(harness.SiteFilter.ClearedTargetKeys);
    }

    [Fact]
    public async Task StartAsync_ClearsSiteFilterAndStopsMonitors_WhenPersistedStudyModeIsDisabled_SM002()
    {
        var harness = CreateHarness(targetKey: "session-2", initialStudyModeEnabled: false);

        var isEnabled = await harness.Controller.StartAsync();

        Assert.False(isEnabled);
        Assert.False(harness.Controller.IsStudyModeEnabled);
        Assert.Equal(0, harness.AppMonitor.StartCalls);
        Assert.Equal(0, harness.FolderMonitor.StartCalls);
        Assert.Equal(1, harness.AppMonitor.StopCalls);
        Assert.Equal(1, harness.FolderMonitor.StopCalls);
        Assert.Empty(harness.SiteFilter.AppliedCalls);
        Assert.Equal(["session-2"], harness.SiteFilter.ClearedTargetKeys);
    }

    [Fact]
    public async Task StopAsync_StopsMonitorsWithoutClearingPersistedState_SoRestartRecovers_SM002()
    {
        var sharedStore = new FakeWhitelistStore(
            initialStudyModeEnabled: false,
            initialConfig: new WhitelistConfig
            {
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            });

        using var firstHarness = CreateHarness(store: sharedStore, targetKey: "restart-target");
        await firstHarness.Controller.SetStudyModeAsync(true);
        await firstHarness.Controller.StopAsync();

        Assert.True(await sharedStore.IsStudyModeEnabledAsync());
        Assert.Equal(1, firstHarness.AppMonitor.StopCalls);
        Assert.Equal(1, firstHarness.FolderMonitor.StopCalls);
        Assert.Empty(firstHarness.SiteFilter.ClearedTargetKeys);

        using var recoveredHarness = CreateHarness(store: sharedStore, targetKey: "restart-target");
        var recoveredState = await recoveredHarness.Controller.StartAsync();

        Assert.True(recoveredState);
        Assert.True(recoveredHarness.Controller.IsStudyModeEnabled);
        Assert.Equal(1, recoveredHarness.AppMonitor.StartCalls);
        Assert.Equal(1, recoveredHarness.FolderMonitor.StartCalls);
        Assert.Single(recoveredHarness.SiteFilter.AppliedCalls);
    }

    [Fact]
    public async Task SnapshotExemptsAlreadyRunningApps_ButNotAlreadyOpenFolders_AndBlocksNewDisallowedOnes_SM003()
    {
        using var harness = CreateHarness(
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("Code", @"C:\Apps\Code.exe")],
                AllowedFolders = [new AllowedFolder("Study", @"C:\Study", AllowSubfolders: true)]
            },
            snapshotProcessIds: [1001]);

        await harness.Controller.SetStudyModeAsync(true);

        // The already-running PID stays exempt (application snapshot, outside the folder fix).
        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(1001, @"C:\Apps\Game.exe"));

        // Allowed new app and allowed folders are ignored.
        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(1002, @"C:\Apps\Code.exe"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:11:0", @"C:\Study\Math"));

        Assert.Empty(harness.AppBlocker.Calls);
        Assert.Empty(harness.FolderBlocker.Calls);

        // New disallowed app launch via monitor event is blocked.
        var appBlockedTcs = harness.AppBlocker.ExpectNextCall();
        harness.AppMonitor.RaiseAppLaunched(new AppLaunchedEvent(2001, @"C:\Apps\Game.exe"));
        var appCall = await appBlockedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2001, appCall.AppLaunch.ProcessId);
        Assert.Equal(@"C:\Apps\Game.exe", appCall.AppLaunch.ExecutablePath);
        Assert.NotNull(appCall.ExemptProcessIds);
        Assert.Contains(1001, appCall.ExemptProcessIds!);

        // New disallowed folder open via monitor event is blocked with its opaque target key.
        var folderBlockedTcs = harness.FolderBlocker.ExpectNextCall();
        harness.FolderMonitor.RaiseFolderOpened(new FolderOpenedEvent("hwnd:12:1", @"C:\Games"));
        var folderCall = await folderBlockedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("hwnd:12:1", folderCall.TargetKey);
        Assert.Equal(@"C:\Games", folderCall.FolderPath);
    }

    [Fact]
    public async Task FirstFolderEventForForbiddenFolderAfterSessionStart_IsBlocked_NoInitialFolderExemption_SM003()
    {
        // The already-open folder window (target "hwnd:10:0") is forbidden: its first monitor event after
        // the session starts must be blocked, whether the path is unchanged or navigated elsewhere.
        using var harness = CreateHarness(
            initialConfig: new WhitelistConfig
            {
                AllowedFolders = [new AllowedFolder("Study", @"C:\Study", AllowSubfolders: true)]
            });

        await harness.Controller.SetStudyModeAsync(true);

        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:10:0", @"C:\Games"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:10:0", @"C:\Games"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:10:0", @"C:\Games\Projects"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:10:0", @"C:\Study"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:10:0", @"C:\Study\Math"));

        Assert.Equal(
            [@"C:\Games", @"C:\Games", @"C:\Games\Projects"],
            harness.FolderBlocker.Calls.Select(call => call.FolderPath).ToArray());
        Assert.All(harness.FolderBlocker.Calls, call => Assert.Equal("hwnd:10:0", call.TargetKey));
    }

    [Fact]
    public async Task FirstFolderEventForForbiddenFolderAfterRecovery_IsBlocked_NoInitialFolderExemption_SM002_SM003()
    {
        // Recovery path: persisted enabled state, controller started with StartAsync (agent restart).
        using var harness = CreateHarness(
            initialStudyModeEnabled: true,
            initialConfig: new WhitelistConfig
            {
                AllowedFolders = [new AllowedFolder("Study", @"C:\Study", AllowSubfolders: true)]
            },
            snapshotProcessIds: [100]);

        Assert.True(await harness.Controller.StartAsync());

        var firstBlocked = harness.FolderBlocker.ExpectNextCall();
        harness.FolderMonitor.RaiseFolderOpened(new FolderOpenedEvent("hwnd:10:0", @"C:\Games"));
        var call = await firstBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("hwnd:10:0", call.TargetKey);
        Assert.Equal(@"C:\Games", call.FolderPath);

        // Allowed folder and subfolder remain usable after recovery.
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:11:0", @"C:\Study"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("hwnd:11:0", @"C:\Study\Math"));
        Assert.Single(harness.FolderBlocker.Calls);
    }

    [Fact]
    public async Task SetStudyModeAsync_False_StopsMonitorsClearsSiteFilterPersistsStateAndClearsSnapshot_SM004()
    {
        using var harness = CreateHarness(
            targetKey: "user-main",
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("Code", @"C:\Apps\Code.exe")],
                AllowedFolders = [new AllowedFolder("Study", @"C:\Study")],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            },
            snapshotProcessIds: [500]);

        await harness.Controller.SetStudyModeAsync(true);
        await harness.Controller.SetStudyModeAsync(false);

        Assert.False(harness.Controller.IsStudyModeEnabled);
        Assert.False(await harness.Store.IsStudyModeEnabledAsync());
        Assert.Equal(1, harness.AppMonitor.StopCalls);
        Assert.Equal(1, harness.FolderMonitor.StopCalls);
        Assert.Equal(["user-main"], harness.SiteFilter.ClearedTargetKeys);

        // Events while disabled are ignored.
        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(999, @"C:\Apps\Game.exe"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("tab:2", @"C:\Games"));
        Assert.Empty(harness.AppBlocker.Calls);
        Assert.Empty(harness.FolderBlocker.Calls);

        // Re-enabling captures a new snapshot (old PID 500 is no longer exempt).
        harness.SnapshotProvider.NextProcessIds = [600];
        await harness.Controller.SetStudyModeAsync(true);

        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(500, @"C:\Apps\Game.exe"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("tab:1", @"C:\Games"));

        Assert.Single(harness.AppBlocker.Calls);
        Assert.Equal(500, harness.AppBlocker.Calls[0].AppLaunch.ProcessId);
        Assert.Single(harness.FolderBlocker.Calls);
        Assert.Equal("tab:1", harness.FolderBlocker.Calls[0].TargetKey);
    }

    [Fact]
    public async Task SaveWhitelistAsync_WhileActive_ReappliesSiteFilterAndUpdatesRuleEvaluation_SM005()
    {
        using var harness = CreateHarness(
            targetKey: "live-update-target",
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("Code", @"C:\Apps\Code.exe")],
                AllowedFolders = [new AllowedFolder("Study", @"C:\Study")],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            });

        await harness.Controller.SetStudyModeAsync(true);
        Assert.Single(harness.SiteFilter.AppliedCalls);

        var updatedConfig = new WhitelistConfig
        {
            AllowedApps =
            [
                new AllowedApp("Code", @"C:\Apps\Code.exe"),
                new AllowedApp("Notes", @"C:\Apps\Notes.exe")
            ],
            AllowedFolders =
            [
                new AllowedFolder("Study", @"C:\Study"),
                new AllowedFolder("Docs", @"C:\Docs")
            ],
            AllowedSites =
            [
                new AllowedSite("Docs", "learn.microsoft.com")
            ]
        };

        await harness.Controller.SaveWhitelistAsync(updatedConfig);

        Assert.Equal(2, harness.SiteFilter.AppliedCalls.Count);
        Assert.Equal("live-update-target", harness.SiteFilter.AppliedCalls[1].TargetKey);
        Assert.Equal("learn.microsoft.com", harness.SiteFilter.AppliedCalls[1].Config.AllowedSites[0].HostPattern);

        // Newly allowed app and folder are permitted immediately without restarting the session.
        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(3001, @"C:\Apps\Notes.exe"));
        await harness.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("win:30", @"C:\Docs"));
        Assert.Empty(harness.AppBlocker.Calls);
        Assert.Empty(harness.FolderBlocker.Calls);

        // Still-disallowed app is blocked.
        await harness.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(3002, @"C:\Apps\Game.exe"));
        Assert.Single(harness.AppBlocker.Calls);
        Assert.Equal(3002, harness.AppBlocker.Calls[0].AppLaunch.ProcessId);
    }

    [Fact]
    public async Task SaveWhitelistAsync_WhileInactive_PersistsWithoutApplyingSiteFilter_SM005()
    {
        using var harness = CreateHarness(targetKey: "inactive-target");

        var updatedConfig = new WhitelistConfig
        {
            AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
        };

        await harness.Controller.SaveWhitelistAsync(updatedConfig);

        var persisted = await harness.Controller.GetWhitelistAsync();
        Assert.Single(persisted.AllowedSites);
        Assert.Empty(harness.SiteFilter.AppliedCalls);
    }

    [Fact]
    public async Task EnableStudyMode_ContinuesAndAppliesSiteFilter_WhenMonitorsThrowOnStart()
    {
        using var harness = CreateHarness(
            targetKey: "fault-tolerant",
            initialConfig: new WhitelistConfig
            {
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            });

        harness.AppMonitor.ThrowOnStart = new InvalidOperationException("WMI unavailable");
        harness.FolderMonitor.ThrowOnStart = new InvalidOperationException("COM unavailable");

        var diagnostics = new List<SessionDiagnosticEvent>();
        harness.Controller.DiagnosticOccurred += (_, e) => diagnostics.Add(e);

        await harness.Controller.SetStudyModeAsync(true);

        Assert.True(harness.Controller.IsStudyModeEnabled);
        Assert.Single(harness.SiteFilter.AppliedCalls);
        Assert.Equal(2, diagnostics.Count(d => d.Level == SessionDiagnosticLevel.Warning));
    }

    [Fact]
    public async Task TwoControllers_WithIndependentFakePorts_DoNotShareStateSnapshotsOrEvents_AC4()
    {
        using var harnessA = CreateHarness(
            targetKey: "user-a",
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("AppA", @"C:\Apps\AppA.exe")],
                AllowedFolders = [new AllowedFolder("FolderA", @"C:\FolderA")],
                AllowedSites = [new AllowedSite("SiteA", "a.example.com")]
            },
            snapshotProcessIds: [111]);

        using var harnessB = CreateHarness(
            targetKey: "user-b",
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("AppB", @"C:\Apps\AppB.exe")],
                AllowedFolders = [new AllowedFolder("FolderB", @"C:\FolderB")],
                AllowedSites = [new AllowedSite("SiteB", "b.example.com")]
            },
            snapshotProcessIds: [222]);

        // Enabling A leaves B completely disabled and untouched.
        await harnessA.Controller.SetStudyModeAsync(true);

        Assert.True(harnessA.Controller.IsStudyModeEnabled);
        Assert.False(harnessB.Controller.IsStudyModeEnabled);
        Assert.Equal(1, harnessA.AppMonitor.StartCalls);
        Assert.Equal(0, harnessB.AppMonitor.StartCalls);
        Assert.Single(harnessA.SiteFilter.AppliedCalls);
        Assert.Equal("user-a", harnessA.SiteFilter.AppliedCalls[0].TargetKey);
        Assert.Empty(harnessB.SiteFilter.AppliedCalls);

        // Now enable B as well.
        await harnessB.Controller.SetStudyModeAsync(true);
        Assert.True(harnessB.Controller.IsStudyModeEnabled);
        Assert.Single(harnessB.SiteFilter.AppliedCalls);
        Assert.Equal("user-b", harnessB.SiteFilter.AppliedCalls[0].TargetKey);

        // Snapshot isolation: PID 111 is exempt in A, but NOT exempt in B.
        await harnessA.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(111, @"C:\Apps\Blocked.exe"));
        await harnessB.Controller.HandleAppLaunchedAsync(new AppLaunchedEvent(111, @"C:\Apps\Blocked.exe"));
        Assert.Empty(harnessA.AppBlocker.Calls);
        Assert.Single(harnessB.AppBlocker.Calls);
        Assert.Equal(111, harnessB.AppBlocker.Calls[0].AppLaunch.ProcessId);

        // Folder isolation: each controller evaluates only its own rules and routes to its own blocker.
        await harnessB.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("win-b:1", @"C:\FolderB"));
        await harnessA.Controller.HandleFolderOpenedAsync(new FolderOpenedEvent("win-b:1", @"C:\FolderB"));
        Assert.Empty(harnessB.FolderBlocker.Calls);
        Assert.Single(harnessA.FolderBlocker.Calls);
        Assert.Equal("win-b:1", harnessA.FolderBlocker.Calls[0].TargetKey);

        // Monitor event isolation: event on A's monitor routes only to A's blocker.
        var aBlocked = harnessA.AppBlocker.ExpectNextCall();
        harnessA.AppMonitor.RaiseAppLaunched(new AppLaunchedEvent(333, @"C:\Apps\AppB.exe"));
        var aCall = await aBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(333, aCall.AppLaunch.ProcessId);
        Assert.Single(harnessB.AppBlocker.Calls); // Still only PID 111 from earlier.

        // Whitelist update isolation: updating A reapplies only A's site filter.
        await harnessA.Controller.SaveWhitelistAsync(new WhitelistConfig
        {
            AllowedApps = [new AllowedApp("AppA", @"C:\Apps\AppA.exe")],
            AllowedSites = [new AllowedSite("UpdatedA", "updated-a.example.com")]
        });
        Assert.Equal(2, harnessA.SiteFilter.AppliedCalls.Count);
        Assert.Single(harnessB.SiteFilter.AppliedCalls);

        // Disable A -> A clears "user-a" and stops, while B stays enabled and continues enforcing.
        await harnessA.Controller.SetStudyModeAsync(false);

        Assert.False(harnessA.Controller.IsStudyModeEnabled);
        Assert.True(harnessB.Controller.IsStudyModeEnabled);
        Assert.Equal(["user-a"], harnessA.SiteFilter.ClearedTargetKeys);
        Assert.Empty(harnessB.SiteFilter.ClearedTargetKeys);

        var bBlocked = harnessB.FolderBlocker.ExpectNextCall();
        harnessB.FolderMonitor.RaiseFolderOpened(new FolderOpenedEvent("win-b:2", @"C:\FolderA"));
        var bCall = await bBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("win-b:2", bCall.TargetKey);
        Assert.Equal(@"C:\FolderA", bCall.FolderPath);
    }

    [Fact]
    public async Task HandleAppLaunchedAsync_RoutesSiteRestrictedPolicyOverride_WhenAllowedAppsEmptyOrIncludesApp_SITE006()
    {
        var store = new FakeWhitelistStore(
            initialStudyModeEnabled: false,
            initialConfig: new WhitelistConfig
            {
                AllowedApps = [],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            });
        var siteRestrictedBlocker = new FakeSiteRestrictedAppBlocker(path =>
            path.EndsWith("opera.exe", StringComparison.OrdinalIgnoreCase));

        using var controller = new SessionController(
            store,
            new RuleEvaluator(PathRules.Windows),
            new FakeAppLaunchMonitor(),
            siteRestrictedBlocker,
            new FakeSiteFilter(),
            new FakeFolderMonitor(),
            new FakeFolderBlocker(),
            new FakeSnapshotProvider());

        await controller.SetStudyModeAsync(true);

        // Unsupported browser is routed to blocker even when AllowedApps is empty.
        await controller.HandleAppLaunchedAsync(new AppLaunchedEvent(7001, @"C:\Apps\opera.exe"));
        Assert.Single(siteRestrictedBlocker.Calls);

        // Supported browser is NOT forced through blocker when AllowedApps is empty.
        await controller.HandleAppLaunchedAsync(new AppLaunchedEvent(7003, @"C:\Apps\firefox.exe"));
        Assert.Single(siteRestrictedBlocker.Calls);

        // Unsupported browser is still routed to blocker even when listed in AllowedApps.
        await controller.SaveWhitelistAsync(new WhitelistConfig
        {
            AllowedApps =
            [
                new AllowedApp("Opera", @"C:\Apps\opera.exe"),
                new AllowedApp("Firefox", @"C:\Apps\firefox.exe")
            ],
            AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
        });
        await controller.HandleAppLaunchedAsync(new AppLaunchedEvent(7002, @"C:\Apps\opera.exe"));
        Assert.Equal(2, siteRestrictedBlocker.Calls.Count);

        // Supported browser / ordinary allowed app in AllowedApps is NOT forced through blocker.
        await controller.HandleAppLaunchedAsync(new AppLaunchedEvent(7004, @"C:\Apps\firefox.exe"));
        Assert.Equal(2, siteRestrictedBlocker.Calls.Count);

        // When AllowedSites is empty, site-restricted override does not trigger.
        await controller.SaveWhitelistAsync(new WhitelistConfig
        {
            AllowedApps = [],
            AllowedSites = []
        });
        await controller.HandleAppLaunchedAsync(new AppLaunchedEvent(7005, @"C:\Apps\opera.exe"));
        Assert.Equal(2, siteRestrictedBlocker.Calls.Count);
    }

    private static ControllerTestHarness CreateHarness(
        FakeWhitelistStore? store = null,
        string targetKey = SessionController.DefaultTargetKey,
        bool initialStudyModeEnabled = false,
        WhitelistConfig? initialConfig = null,
        IEnumerable<int>? snapshotProcessIds = null)
    {
        var whitelistStore = store ?? new FakeWhitelistStore(initialStudyModeEnabled, initialConfig);
        var appMonitor = new FakeAppLaunchMonitor();
        var appBlocker = new FakeAppBlocker();
        var siteFilter = new FakeSiteFilter();
        var folderMonitor = new FakeFolderMonitor();
        var folderBlocker = new FakeFolderBlocker();
        var snapshotProvider = new FakeSnapshotProvider(snapshotProcessIds);

        var controller = new SessionController(
            whitelistStore,
            new RuleEvaluator(PathRules.Windows),
            appMonitor,
            appBlocker,
            siteFilter,
            folderMonitor,
            folderBlocker,
            snapshotProvider,
            targetKey);

        return new ControllerTestHarness(
            controller,
            whitelistStore,
            appMonitor,
            appBlocker,
            siteFilter,
            folderMonitor,
            folderBlocker,
            snapshotProvider);
    }

    private sealed class ControllerTestHarness(
        SessionController controller,
        FakeWhitelistStore store,
        FakeAppLaunchMonitor appMonitor,
        FakeAppBlocker appBlocker,
        FakeSiteFilter siteFilter,
        FakeFolderMonitor folderMonitor,
        FakeFolderBlocker folderBlocker,
        FakeSnapshotProvider snapshotProvider) : IDisposable
    {
        public SessionController Controller { get; } = controller;
        public FakeWhitelistStore Store { get; } = store;
        public FakeAppLaunchMonitor AppMonitor { get; } = appMonitor;
        public FakeAppBlocker AppBlocker { get; } = appBlocker;
        public FakeSiteFilter SiteFilter { get; } = siteFilter;
        public FakeFolderMonitor FolderMonitor { get; } = folderMonitor;
        public FakeFolderBlocker FolderBlocker { get; } = folderBlocker;
        public FakeSnapshotProvider SnapshotProvider { get; } = snapshotProvider;

        public void Dispose()
        {
            Controller.Dispose();
        }
    }

    private sealed class FakeWhitelistStore : IWhitelistStore
    {
        private WhitelistConfig _config;
        private bool _studyModeEnabled;

        public FakeWhitelistStore(bool initialStudyModeEnabled = false, WhitelistConfig? initialConfig = null)
        {
            _studyModeEnabled = initialStudyModeEnabled;
            _config = initialConfig ?? new WhitelistConfig();
        }

        public Task<WhitelistConfig> LoadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_config);
        }

        public Task SaveAsync(WhitelistConfig config, CancellationToken cancellationToken = default)
        {
            _config = config;
            return Task.CompletedTask;
        }

        public Task<bool> IsStudyModeEnabledAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_studyModeEnabled);
        }

        public Task SetStudyModeEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            _studyModeEnabled = enabled;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAppLaunchMonitor : IAppLaunchMonitor
    {
        public int StartCalls { get; private set; }
        public int StopCalls { get; private set; }
        public Exception? ThrowOnStart { get; set; }

        public event EventHandler<AppLaunchedEvent>? AppLaunched;

        public void Start()
        {
            StartCalls++;
            if (ThrowOnStart is not null)
            {
                throw ThrowOnStart;
            }
        }

        public void Stop()
        {
            StopCalls++;
        }

        public void RaiseAppLaunched(AppLaunchedEvent args)
        {
            AppLaunched?.Invoke(this, args);
        }
    }

    private sealed record AppBlockCall(AppLaunchedEvent AppLaunch, WhitelistConfig Config, IReadOnlySet<int>? ExemptProcessIds);

    private sealed class FakeAppBlocker : IAppBlocker
    {
        private readonly object _sync = new();
        private TaskCompletionSource<AppBlockCall>? _nextCallTcs;

        public List<AppBlockCall> Calls { get; } = [];

        public TaskCompletionSource<AppBlockCall> ExpectNextCall()
        {
            lock (_sync)
            {
                _nextCallTcs = new TaskCompletionSource<AppBlockCall>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _nextCallTcs;
            }
        }

        public Task EnforceAsync(
            AppLaunchedEvent appLaunch,
            WhitelistConfig config,
            IReadOnlySet<int>? exemptProcessIds = null,
            CancellationToken cancellationToken = default)
        {
            var call = new AppBlockCall(appLaunch, config, exemptProcessIds);
            TaskCompletionSource<AppBlockCall>? tcs;

            lock (_sync)
            {
                Calls.Add(call);
                tcs = _nextCallTcs;
                _nextCallTcs = null;
            }

            tcs?.TrySetResult(call);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSiteRestrictedAppBlocker(Func<string, bool> shouldBlockDuringSiteRestriction)
        : IAppBlocker, ISiteRestrictedAppPolicy
    {
        public List<AppBlockCall> Calls { get; } = [];

        public bool ShouldBlockDuringSiteRestriction(string executablePath)
        {
            return shouldBlockDuringSiteRestriction(executablePath);
        }

        public Task EnforceAsync(
            AppLaunchedEvent appLaunch,
            WhitelistConfig config,
            IReadOnlySet<int>? exemptProcessIds = null,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(new AppBlockCall(appLaunch, config, exemptProcessIds));
            return Task.CompletedTask;
        }
    }

    private sealed record SiteFilterApplyCall(string TargetKey, WhitelistConfig Config);

    private sealed class FakeSiteFilter : ISiteFilter
    {
        public List<SiteFilterApplyCall> AppliedCalls { get; } = [];
        public List<string> ClearedTargetKeys { get; } = [];

        public Task ApplyAsync(string targetKey, WhitelistConfig config, CancellationToken cancellationToken = default)
        {
            AppliedCalls.Add(new SiteFilterApplyCall(targetKey, config));
            return Task.CompletedTask;
        }

        public Task ClearAsync(string targetKey, CancellationToken cancellationToken = default)
        {
            ClearedTargetKeys.Add(targetKey);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeFolderMonitor : IFolderMonitor
    {
        public int StartCalls { get; private set; }
        public int StopCalls { get; private set; }
        public Exception? ThrowOnStart { get; set; }

        public event EventHandler<FolderOpenedEvent>? FolderOpened;

        public void Start()
        {
            StartCalls++;
            if (ThrowOnStart is not null)
            {
                throw ThrowOnStart;
            }
        }

        public void Stop()
        {
            StopCalls++;
        }

        public void RaiseFolderOpened(FolderOpenedEvent args)
        {
            FolderOpened?.Invoke(this, args);
        }
    }

    private sealed record FolderBlockCall(string TargetKey, string FolderPath, WhitelistConfig Config);

    private sealed class FakeFolderBlocker : IFolderBlocker
    {
        private readonly object _sync = new();
        private TaskCompletionSource<FolderBlockCall>? _nextCallTcs;

        public List<FolderBlockCall> Calls { get; } = [];

        public TaskCompletionSource<FolderBlockCall> ExpectNextCall()
        {
            lock (_sync)
            {
                _nextCallTcs = new TaskCompletionSource<FolderBlockCall>(TaskCreationOptions.RunContinuationsAsynchronously);
                return _nextCallTcs;
            }
        }

        public Task EnforceAsync(
            string targetKey,
            string folderPath,
            WhitelistConfig config,
            CancellationToken cancellationToken = default)
        {
            var call = new FolderBlockCall(targetKey, folderPath, config);
            TaskCompletionSource<FolderBlockCall>? tcs;

            lock (_sync)
            {
                Calls.Add(call);
                tcs = _nextCallTcs;
                _nextCallTcs = null;
            }

            tcs?.TrySetResult(call);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSnapshotProvider : ISessionSnapshotProvider
    {
        public FakeSnapshotProvider(IEnumerable<int>? processIds = null)
        {
            NextProcessIds = processIds is null ? [] : [.. processIds];
        }

        public HashSet<int> NextProcessIds { get; set; }

        public Task<CapturedSessionSnapshot> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CapturedSessionSnapshot(
                new HashSet<int>(NextProcessIds),
                DateTimeOffset.UtcNow));
        }
    }
}
