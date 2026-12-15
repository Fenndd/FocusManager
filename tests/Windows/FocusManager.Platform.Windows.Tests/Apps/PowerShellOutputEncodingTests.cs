using FocusManager.Platform.Windows.Apps;
using Xunit;

namespace FocusManager.Platform.Windows.Tests.Apps;

/// <summary>
/// Host round trip through the same child-process pipeline the package listing uses. It only echoes a string, so it
/// is read-only. It fails if the child writes UTF-8 that the parent decodes with a different encoding (mojibake),
/// or if a byte order mark leaks into the output.
/// </summary>
public sealed class PowerShellOutputEncodingTests
{
    [Fact]
    public async Task Cyrillic_output_round_trips_unchanged_through_the_UTF8_pipeline()
    {
        const string text = "Калькулятор Часы Ёжик";
        var source = new PowerShellPackageSource();

        var output = await source.RunScriptAsync($"Write-Output '{text}'", CancellationToken.None);

        Assert.Equal(text, output.Trim());
        Assert.DoesNotContain('﻿', output);
    }

    [Fact]
    public void Output_encoding_is_UTF8_without_byte_order_mark()
    {
        var encoding = PowerShellPackageSource.Utf8WithoutBom;

        Assert.Equal(System.Text.Encoding.UTF8.CodePage, encoding.CodePage);
        Assert.Empty(encoding.GetPreamble());
    }
}
