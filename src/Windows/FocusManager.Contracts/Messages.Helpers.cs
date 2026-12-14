namespace FocusManager.Contracts;

public sealed partial record WhitelistConfigDto
{
    public static WhitelistConfigDto Empty { get; } = new(
        Array.Empty<AllowedAppDto>(),
        Array.Empty<AllowedFolderDto>(),
        Array.Empty<AllowedSiteDto>());
}

public sealed partial record AgentResponseEnvelope
{
    public static AgentResponseEnvelope Ok(
        StudyModeStatusResponse? studyModeStatus = null,
        GetWhitelistResponse? whitelist = null)
    {
        return new AgentResponseEnvelope(true, null, studyModeStatus, whitelist);
    }

    public static AgentResponseEnvelope Fail(string error)
    {
        return new AgentResponseEnvelope(false, error);
    }
}
