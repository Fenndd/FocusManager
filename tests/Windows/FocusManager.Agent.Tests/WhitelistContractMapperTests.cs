using FocusManager.Contracts;
using FocusManager.Core.Models;
using Xunit;

namespace FocusManager.Agent.Tests;

public sealed class WhitelistContractMapperTests
{
    [Fact]
    public void ToDto_And_ToCore_RoundTrip_EmptyConfig()
    {
        var core = new WhitelistConfig();

        var dto = WhitelistContractMapper.ToDto(core);
        Assert.Empty(dto.AllowedApps);
        Assert.Empty(dto.AllowedFolders);
        Assert.Empty(dto.AllowedSites);

        var roundTripped = WhitelistContractMapper.ToCore(dto);
        Assert.Empty(roundTripped.AllowedApps);
        Assert.Empty(roundTripped.AllowedFolders);
        Assert.Empty(roundTripped.AllowedSites);
    }

    [Fact]
    public void ToDto_And_ToCore_RoundTrip_PopulatedConfig()
    {
        var core = new WhitelistConfig
        {
            AllowedApps =
            [
                new AllowedApp("VS Code", @"C:\Program Files\Microsoft VS Code\Code.exe"),
                new AllowedApp("Terminal", @"C:\Windows\System32\wt.exe")
            ],
            AllowedFolders =
            [
                new AllowedFolder("Notes", @"D:\Study\Notes", AllowSubfolders: true),
                new AllowedFolder("Inbox", @"D:\Study\Inbox", AllowSubfolders: false)
            ],
            AllowedSites =
            [
                new AllowedSite("Wikipedia", "wikipedia.org"),
                new AllowedSite("Microsoft Docs", "*.microsoft.com")
            ]
        };

        var dto = WhitelistContractMapper.ToDto(core);

        Assert.Equal(2, dto.AllowedApps.Count);
        Assert.Equal(new AllowedAppDto("VS Code", @"C:\Program Files\Microsoft VS Code\Code.exe"), dto.AllowedApps[0]);
        Assert.Equal(new AllowedAppDto("Terminal", @"C:\Windows\System32\wt.exe"), dto.AllowedApps[1]);

        Assert.Equal(2, dto.AllowedFolders.Count);
        Assert.Equal(new AllowedFolderDto("Notes", @"D:\Study\Notes", true), dto.AllowedFolders[0]);
        Assert.Equal(new AllowedFolderDto("Inbox", @"D:\Study\Inbox", false), dto.AllowedFolders[1]);

        Assert.Equal(2, dto.AllowedSites.Count);
        Assert.Equal(new AllowedSiteDto("Wikipedia", "wikipedia.org"), dto.AllowedSites[0]);
        Assert.Equal(new AllowedSiteDto("Microsoft Docs", "*.microsoft.com"), dto.AllowedSites[1]);

        var roundTripped = WhitelistContractMapper.ToCore(dto);

        Assert.Equal(core.AllowedApps, roundTripped.AllowedApps);
        Assert.Equal(core.AllowedFolders, roundTripped.AllowedFolders);
        Assert.Equal(core.AllowedSites, roundTripped.AllowedSites);
    }

    [Fact]
    public void Mapper_ThrowsOnNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => WhitelistContractMapper.ToDto(null!));
        Assert.Throws<ArgumentNullException>(() => WhitelistContractMapper.ToCore(null!));
    }
}
