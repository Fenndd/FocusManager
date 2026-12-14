using System.Diagnostics;
using FocusManager.Agent.Enforcement;
using FocusManager.Agent.Tests.TestDoubles;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using FocusManager.Platform.Windows;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FocusManager.Agent.Tests;

public sealed class AppEnforcerTests
{
    private static WhitelistConfig RestrictedConfig() => new()
    {
        AllowedApps = [new AllowedApp("Code", @"C:\Apps\Code.exe")]
    };

    [Fact]
    public async Task EnforceAsync_DoesNothing_WhenProcessIdIsExempt()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(123456, @"C:\\Apps\\blocked.exe"),
            RestrictedConfig(),
            exemptProcessIds: new HashSet<int> { 123456 });

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_Ignores_KnownSystemProcessName()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(Environment.ProcessId, @"C:\\Windows\\explorer.exe"),
            RestrictedConfig());

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_Ignores_NonRootedExecutablePath()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(Environment.ProcessId, "svchost.exe"),
            RestrictedConfig());

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_Ignores_AnyProcessUnderWindowsDirectory()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(Environment.ProcessId, @"C:\\Windows\\System32\\calc.exe"),
            RestrictedConfig());

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_Ignores_AnyProcessUnderWindowsAppsDirectory()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(Environment.ProcessId, @"C:\\Program Files\\WindowsApps\\SomeApp\\App.exe"),
            RestrictedConfig());

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_DoesNothing_WhenApplicationIsAllowed()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        var config = new WhitelistConfig
        {
            AllowedApps = [new AllowedApp("Notepad", @"C:\\Windows\\System32\\notepad.exe")]
        };

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(Environment.ProcessId, @"C:\\Windows\\System32\\notepad.exe"),
            config);

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_DoesNotNotify_WhenProcessCannotBeTerminated()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        await sut.EnforceAsync(
            new ProcessStartedEventArgs(-1, @"C:\\Apps\\blocked.exe"),
            RestrictedConfig());

        Assert.Empty(notifier.Blocked);
    }

    [Fact]
    public async Task EnforceAsync_DoesNothing_WhenAllowedAppsIsEmpty()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "ping.exe"),
            Arguments = "-n 30 127.0.0.1",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        });

        Assert.NotNull(process);

        try
        {
            await Task.Delay(200);

            await sut.EnforceAsync(
                new ProcessStartedEventArgs(process!.Id, @"C:\\Apps\\anything.exe"),
                new WhitelistConfig());

            Assert.False(process.HasExited);
            Assert.Empty(notifier.Blocked);
        }
        finally
        {
            try
            {
                if (process is { HasExited: false })
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }
    }

    [Fact]
    public async Task EnforceAsync_Notifies_WhenDeniedProcessWasKilled()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        // Use a fully qualified system executable that neither depends on PATH resolution
        // (Git Bash puts GNU timeout first) nor on stdin/console (timeout.exe fails when input is redirected).
        // ping.exe -n 30 against loopback stays alive for roughly 29 seconds.
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "ping.exe"),
            Arguments = "-n 30 127.0.0.1",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        });

        Assert.NotNull(process);

        try
        {
            await Task.Delay(200);

            await sut.EnforceAsync(
                new ProcessStartedEventArgs(process!.Id, @"C:\\Apps\\blocked.exe"),
                RestrictedConfig());

            process.WaitForExit(3000);

            Assert.Single(notifier.Blocked);
            Assert.Contains("Blocked Application", notifier.Blocked[0].Title, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try
            {
                if (process is { HasExited: false })
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best-effort cleanup only.
            }
        }
    }

    [Theory]
    [InlineData(@"C:\Users\u\AppData\Local\Programs\Opera GX\opera.exe")]
    [InlineData(@"C:\Program Files\Waterfox\waterfox.exe")]
    [InlineData(@"C:\Program Files\WindowsApps\DuckDuckGo.DesktopBrowser\DuckDuckGo.exe")]
    public async Task EnforceAsync_BlocksUnsupportedBrowser_WhenSitesAreRestrictedAndAllowedAppsIsEmpty_SITE006(string browserPath)
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        using var process = StartLongLivedTestProcess();
        try
        {
            await Task.Delay(200);

            var config = new WhitelistConfig
            {
                AllowedApps = [],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            };

            await sut.EnforceAsync(new ProcessStartedEventArgs(process.Id, browserPath), config);

            Assert.True(process.WaitForExit(3000));
            Assert.Single(notifier.Blocked);
            Assert.Contains("SITE-006", notifier.Blocked[0].Details, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            TryKill(process);
        }
    }

    [Fact]
    public async Task EnforceAsync_BlocksUnsupportedBrowser_EvenWhenListedInAllowedApps_WhenSitesAreRestricted_SITE006()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);
        const string operaPath = @"C:\Users\u\AppData\Local\Programs\Opera GX\opera.exe";

        using var process = StartLongLivedTestProcess();
        try
        {
            await Task.Delay(200);

            var config = new WhitelistConfig
            {
                AllowedApps = [new AllowedApp("Opera", operaPath)],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            };

            await sut.EnforceAsync(new ProcessStartedEventArgs(process.Id, operaPath), config);

            Assert.True(process.WaitForExit(3000));
            Assert.Single(notifier.Blocked);
        }
        finally
        {
            TryKill(process);
        }
    }

    [Fact]
    public async Task EnforceAsync_DoesNotBlockUnsupportedBrowser_WhenAllowedSitesIsEmpty_SITE004()
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        using var process = StartLongLivedTestProcess();
        try
        {
            await Task.Delay(200);

            await sut.EnforceAsync(
                new ProcessStartedEventArgs(process.Id, @"C:\Users\u\AppData\Local\Programs\Opera GX\opera.exe"),
                new WhitelistConfig());

            Assert.False(process.HasExited);
            Assert.Empty(notifier.Blocked);
        }
        finally
        {
            TryKill(process);
        }
    }

    [Theory]
    [InlineData(@"C:\Program Files\Mozilla Firefox\firefox.exe")]
    [InlineData(@"C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe")]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")]
    public async Task EnforceAsync_DoesNotBlockSupportedBrowser_WhenSitesAreRestrictedAndAllowedAppsIsEmpty(string browserPath)
    {
        var notifier = new RecordingNotifier();
        var sut = new AppEnforcer(new RuleEvaluator(PathRules.Windows), notifier, NullLogger<AppEnforcer>.Instance);

        using var process = StartLongLivedTestProcess();
        try
        {
            await Task.Delay(200);

            var config = new WhitelistConfig
            {
                AllowedApps = [],
                AllowedSites = [new AllowedSite("Wiki", "wikipedia.org")]
            };

            await sut.EnforceAsync(new ProcessStartedEventArgs(process.Id, browserPath), config);

            Assert.False(process.HasExited);
            Assert.Empty(notifier.Blocked);
        }
        finally
        {
            TryKill(process);
        }
    }

    private static Process StartLongLivedTestProcess()
    {
        var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "ping.exe"),
            Arguments = "-n 30 127.0.0.1",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        });

        Assert.NotNull(process);
        return process!;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
