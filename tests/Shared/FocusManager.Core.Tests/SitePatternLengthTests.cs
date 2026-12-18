using FocusManager.Core.Rules;
using Xunit;

namespace FocusManager.Core.Tests;

public sealed class SitePatternLengthTests
{
    // Four labels; the last label controls the length without invalidating a DNS label.
    private static string Host(int lastLabelLength) =>
        string.Join(".", new string('a', 63), new string('b', 63), new string('c', 63), new string('d', lastLabelLength));

    [Theory]
    [InlineData(63, "", "", true)]
    [InlineData(62, "", ".", true)]
    [InlineData(63, "", ".", false)]
    [InlineData(61, "*.", "", true)]
    [InlineData(62, "*.", "", false)]
    public void BoundsTheCompleteCanonicalPattern(int lastLabelLength, string prefix, string suffix, bool valid)
    {
        var pattern = prefix + Host(lastLabelLength) + suffix;
        Assert.Equal(valid ? pattern : null, SiteInputNormalizer.NormalizePattern(pattern));
    }

    [Theory]
    [InlineData(62, true)]
    [InlineData(63, false)]
    public void BoundsTheExtractedHostRatherThanTheWholeUrl(int lastLabelLength, bool valid)
    {
        var host = Host(lastLabelLength) + ".";
        var url = $"https://{host}/a/long/path?from=profile";
        Assert.Equal(valid ? host : null, SiteInputNormalizer.NormalizePattern(url));
        Assert.Equal(valid, SiteInputNormalizer.IsDuplicate(url, [host]));
    }

    [Fact]
    public void SchemaCountsUnicodeCodePointsNotUtf16Units()
    {
        var label = string.Concat(Enumerable.Repeat("\U00010428", 14));
        var host = string.Join(".", Enumerable.Repeat(label, 9));
        Assert.True(host.Length > 255);
        Assert.Equal(host, SiteInputNormalizer.NormalizePattern(host));
    }
}
