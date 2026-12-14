using FocusManager.Core.Models;

namespace FocusManager.Contracts;

public static class WhitelistContractMapper
{
    public static WhitelistConfigDto ToDto(WhitelistConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return new WhitelistConfigDto(
            config.AllowedApps
                .Select(x => new AllowedAppDto(x.DisplayName, x.ExecutablePath))
                .ToList(),
            config.AllowedFolders
                .Select(x => new AllowedFolderDto(x.DisplayName, x.FolderPath, x.AllowSubfolders))
                .ToList(),
            config.AllowedSites
                .Select(x => new AllowedSiteDto(x.DisplayName, x.HostPattern))
                .ToList());
    }

    public static WhitelistConfig ToCore(WhitelistConfigDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        return new WhitelistConfig
        {
            AllowedApps = dto.AllowedApps
                .Select(x => new AllowedApp(x.DisplayName, x.ExecutablePath))
                .ToList(),
            AllowedFolders = dto.AllowedFolders
                .Select(x => new AllowedFolder(x.DisplayName, x.FolderPath, x.AllowSubfolders))
                .ToList(),
            AllowedSites = dto.AllowedSites
                .Select(x => new AllowedSite(x.DisplayName, x.HostPattern))
                .ToList()
        };
    }
}
