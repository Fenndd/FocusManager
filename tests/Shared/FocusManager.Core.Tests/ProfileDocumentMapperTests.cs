using FocusManager.Core.Models;
using FocusManager.Core.Profiles;
using Xunit;

namespace FocusManager.Core.Tests;

/// <summary>
/// Storage mapping of T021 profile documents (T029), checked against the contract examples.
/// </summary>
public sealed class ProfileDocumentMapperTests
{
    private static string ReadExample(string relativePath)
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "profile-model", relativePath));
    }

    [Theory]
    [InlineData("valid/profile-study-allowlist.json", "study", "Study", ProfileMode.Allowlist, 0, 3L, false)]
    [InlineData("valid/profile-sleep-blocklist.json", "sleep", "Sleep", ProfileMode.Blocklist, 1, 2L, false)]
    [InlineData("valid/profile-tombstoned.json", "old-exam", "Old Exam", ProfileMode.Allowlist, 2, 4L, true)]
    public void ValidContractExample_MapsIndexedFields_AndKeepsDocumentVerbatim(
        string path, string profileId, string name, ProfileMode mode, int sortOrder, long revision, bool deleted)
    {
        var json = ReadExample(path);

        var profile = ProfileDocumentMapper.FromJson(json);

        Assert.Equal(profileId, profile.ProfileId);
        Assert.Equal(ProfileDocumentMapper.SupportedSchemaVersion, profile.SchemaVersion);
        Assert.Equal(name, profile.Name);
        Assert.Equal(mode, profile.Mode);
        Assert.Equal(sortOrder, profile.SortOrder);
        Assert.Equal(revision, profile.Revision);
        Assert.Equal(deleted, profile.Deleted);
        Assert.Same(json, profile.DocumentJson);
    }

    [Theory]
    [InlineData("invalid/invalid-mode.json")]
    [InlineData("invalid/missing-schema-version.json")]
    [InlineData("invalid/strict-missing-config.json")]
    [InlineData("invalid/tombstone-missing-deleted-at.json")]
    [InlineData("invalid/subscription-field-in-account.json")]
    [InlineData("valid/user-preferences-default.json")]
    [InlineData("valid/device-local-sessions.json")]
    public void InvalidOrNonProfileDocument_IsRejected(string path)
    {
        Assert.Throws<ProfileDocumentException>(() => ProfileDocumentMapper.FromJson(ReadExample(path)));
    }

    [Theory]
    [InlineData("\"schemaVersion\": 3", "\"schemaVersion\": 99")]
    [InlineData("[\"sat\", \"sun\"]", "[\"sun\", \"sun\"]")]
    [InlineData("[\"sat\", \"sun\"]", "[\"never\"]")]
    [InlineData("\"profileId\": \"study\"", "\"profileId\": \"-study\"")]
    [InlineData("\"name\": \"Study\"", "\"name\": \"\"")]
    [InlineData("\"sortOrder\": 0", "\"sortOrder\": -1")]
    [InlineData("\"revision\": 3", "\"revision\": 0")]
    [InlineData("\"level\": \"strict\"", "\"level\": \"unknown\"")]
    [InlineData("\"profileId\": \"study\"", "\"profileId\": \"study\\n\"")]
    public void ChangedStudyExample_IsRejected(string original, string replacement)
    {
        var json = ReadExample("valid/profile-study-allowlist.json");
        Assert.Contains(original, json);

        Assert.Throws<ProfileDocumentException>(() => ProfileDocumentMapper.FromJson(json.Replace(original, replacement)));
    }

    private const string TombstoneDeletedAt = "\"deletedAtUtc\": \"2026-12-11T12:00:00Z\"";

    [Theory]
    [InlineData("\"2026-12-11T12:00:00Z\"")]
    [InlineData("\"2026-12-11T12:00:00.123456789Z\"")]
    [InlineData("\"2026-12-11T13:00:00.5+01:00\"")]
    [InlineData("\"2026-12-11T07:00:00-05:00\"")]
    public void TombstoneWithContractTimestamp_IsAccepted(string deletedAt)
    {
        var json = ReadExample("valid/profile-tombstoned.json");
        Assert.Contains(TombstoneDeletedAt, json);

        var profile = ProfileDocumentMapper.FromJson(json.Replace(TombstoneDeletedAt, $"\"deletedAtUtc\": {deletedAt}"));

        Assert.True(profile.Deleted);
    }

    [Theory]
    [InlineData("\"yesterday\"")]
    [InlineData("\"\"")]
    [InlineData("\"2026-12-11\"")]
    [InlineData("\"2026-12-11 12:00:00Z\"")]
    [InlineData("\"2026-12-11T12:00:00\"")]
    [InlineData("\"2026-12-11T12:00:00.1234567890Z\"")]
    [InlineData("\"2026-12-11T12:00:00+0100\"")]
    [InlineData("\"2026-12-11T12:00:00Z\\n\"")]
    [InlineData("\"\u0662026-12-11T12:00:00Z\"")]
    [InlineData("12345")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void TombstoneWithNonTimestampDeletedAt_IsRejected(string deletedAt)
    {
        var json = ReadExample("valid/profile-tombstoned.json");
        Assert.Contains(TombstoneDeletedAt, json);

        Assert.Throws<ProfileDocumentException>(
            () => ProfileDocumentMapper.FromJson(json.Replace(TombstoneDeletedAt, $"\"deletedAtUtc\": {deletedAt}")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{")]
    public void NonObjectText_IsRejected(string json)
    {
        Assert.Throws<ProfileDocumentException>(() => ProfileDocumentMapper.FromJson(json));
    }
}
