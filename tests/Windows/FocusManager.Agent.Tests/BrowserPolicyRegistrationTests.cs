using System.Text.RegularExpressions;
using FocusManager.Agent.Composition;
using FocusManager.Platform.Windows;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusManager.Agent.Tests;

/// <summary>
/// T013 fix round 1 (DEFECT-1): the agent registered <see cref="WindowsBrowserPolicyRegistry"/> with
/// <c>AddSingleton&lt;T&gt;()</c>, so the container injected an empty browser list and the running agent wrote no policy.
/// These tests resolve the production registration through a real container and check that it holds the six catalog browsers.
/// </summary>
public sealed class BrowserPolicyRegistrationTests
{
    [Fact]
    public void AddBrowserPolicyRegistry_ResolvesRegistryThatHoldsTheSixCatalogBrowsers()
    {
        using var provider = new ServiceCollection().AddBrowserPolicyRegistry().BuildServiceProvider();

        var registry = Assert.IsType<WindowsBrowserPolicyRegistry>(provider.GetRequiredService<IBrowserPolicyRegistry>());

        Assert.Equal(6, registry.Browsers.Count);
        Assert.Equal(
            BrowserPolicyCatalog.SupportedBrowsers.Select(browser => browser.Id),
            registry.Browsers.Select(browser => browser.Id));
    }

    [Fact]
    public void AddBrowserPolicyRegistry_ReturnsTheSameInstanceForBothRegistrations()
    {
        using var provider = new ServiceCollection().AddBrowserPolicyRegistry().BuildServiceProvider();

        var concrete = provider.GetRequiredService<WindowsBrowserPolicyRegistry>();
        var abstraction = provider.GetRequiredService<IBrowserPolicyRegistry>();

        Assert.Same(concrete, abstraction);
    }

    [Fact]
    public void ProgramCs_RegistersBrowserPolicyOnlyThroughTheCompositionExtension()
    {
        var program = File.ReadAllText(FindProgramCs());

        // The top-level statements must call the extension...
        Assert.Matches(@"(?m)^\s*builder\.Services\.AddBrowserPolicyRegistry\(\)\s*;", program);

        // ...and no statement may let the container construct the registry from its own constructors (DEFECT-1).
        foreach (Match registration in Regex.Matches(program, @"AddSingleton<WindowsBrowserPolicyRegistry>\([^;]*;"))
        {
            Assert.Fail("Program.cs must not register WindowsBrowserPolicyRegistry by type: " + registration.Value);
        }
    }

    private static string FindProgramCs()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "Windows", "FocusManager.Agent", "Program.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("src/Windows/FocusManager.Agent/Program.cs was not found above " + AppContext.BaseDirectory);
    }
}
