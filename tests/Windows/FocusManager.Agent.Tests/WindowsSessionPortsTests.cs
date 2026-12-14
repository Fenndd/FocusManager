using FocusManager.Agent.Enforcement;
using FocusManager.Agent.Monitoring;
using FocusManager.Agent.Services;
using FocusManager.Agent.Tests.TestDoubles;
using FocusManager.Core.Abstractions;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using FocusManager.Platform.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FocusManager.Agent.Tests;

public sealed class WindowsSessionPortsTests
{
    [Fact]
    public async Task SessionSnapshotService_AsISessionSnapshotProvider_IncludesCurrentProcessId()
    {
        ISessionSnapshotProvider provider = new SessionSnapshotService(new ExplorerInterop());

        var snapshot = await provider.CaptureSnapshotAsync();

        Assert.Contains(Environment.ProcessId, snapshot.ExistingProcessIds);
        Assert.All(snapshot.ExistingFolderPathsByTargetKey, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Key));
            Assert.False(string.IsNullOrWhiteSpace(entry.Value));
        });
    }

    [Fact]
    public void ExplorerTargetKey_RoundTripsWindowHandleAndShellIndex()
    {
        var key = ExplorerTargetKey.Format(4242, 3);
        var args = ExplorerTargetKey.ToEventArgs(key, @"C:\Blocked");

        Assert.Equal("4242:3", key);
        Assert.Equal(4242, args.WindowHandle);
        Assert.Equal(3, args.ShellWindowIndex);
        Assert.Equal(@"C:\Blocked", args.FolderPath);
    }

    [Fact]
    public async Task SiteEnforcer_AsISiteFilter_RejectsBlankTargetKey()
    {
        ISiteFilter filter = new SiteEnforcer(new ChromePolicyRegistry("Software\\FocusManager.Tests\\Unused"));

        await Assert.ThrowsAsync<ArgumentException>(() => filter.ApplyAsync(" ", new WhitelistConfig()));
        await Assert.ThrowsAsync<ArgumentException>(() => filter.ClearAsync(""));
    }

    [Fact]
    public async Task FolderEnforcer_AsIFolderBlocker_RoutesOpaqueTargetKeyToNavigator()
    {
        var notifier = new RecordingNotifier();
        var navigator = new SingleTabNavigator(new ExplorerWindowTarget(777, 2), @"C:\Blocked", @"C:\Study");
        IFolderBlocker blocker = new FolderEnforcer(
            new RuleEvaluator(PathRules.Windows),
            navigator,
            notifier,
            NullLogger<FolderEnforcer>.Instance);

        var config = new WhitelistConfig
        {
            AllowedFolders = [new AllowedFolder("Study", @"C:\Study")]
        };

        await blocker.EnforceAsync(ExplorerTargetKey.Format(777, 2), @"C:\Blocked", config);

        Assert.Single(navigator.GoBackTargets);
        Assert.Equal(777, navigator.GoBackTargets[0].WindowHandle);
        Assert.Equal(2, navigator.GoBackTargets[0].ShellWindowIndex);
        Assert.Single(notifier.Blocked);
    }

    private sealed class SingleTabNavigator(
        ExplorerWindowTarget expectedTarget,
        string initialPath,
        string backPath) : IExplorerNavigator
    {
        private string _currentPath = initialPath;

        public List<ExplorerWindowTarget> GoBackTargets { get; } = [];

        public Task<bool> RedirectToAllowedFolderAsync(string targetFolderPath, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> RedirectExplorerWindowToAllowedFolderAsync(
            ExplorerWindowTarget target,
            string targetFolderPath,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> CloseExplorerWindowAsync(ExplorerWindowTarget target, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<bool> GoBackExplorerWindowAsync(ExplorerWindowTarget target, CancellationToken cancellationToken = default)
        {
            if (target.WindowHandle == expectedTarget.WindowHandle &&
                target.ShellWindowIndex == expectedTarget.ShellWindowIndex)
            {
                GoBackTargets.Add(target);
                _currentPath = backPath;
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }

        public Task<string?> GetCurrentFolderPathAsync(ExplorerWindowTarget target, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string?>(
                target.WindowHandle == expectedTarget.WindowHandle &&
                target.ShellWindowIndex == expectedTarget.ShellWindowIndex
                    ? _currentPath
                    : null);
        }
    }
}
