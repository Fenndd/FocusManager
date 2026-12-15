using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Lists installed packages of the current user with the built-in <c>Get-AppxPackage</c> cmdlet in Windows PowerShell
/// (no installs, no changes). The output is JSON so no text parsing of table layouts is needed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PowerShellPackageSource : IPackageSource
{
    // The child writes UTF-8 without a byte order mark; the parent reads with the same encoding. A BOM would
    // otherwise appear as a leading U+FEFF in the JSON.
    internal static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private const string ConsoleEncodingPrelude =
        "[Console]::OutputEncoding = New-Object -TypeName System.Text.UTF8Encoding -ArgumentList $false; ";

    private const string PackageListingCommand =
        "Get-AppxPackage | Select-Object Name, Publisher, PackageFamilyName, PackageFullName, InstallLocation, " +
        "IsFramework, IsResourcePackage | ConvertTo-Json -Compress";

    private const int MaxErrorLength = 300;

    private readonly string _powerShellPath;
    private readonly TimeSpan _timeout;

    public PowerShellPackageSource(string? powerShellPath = null, TimeSpan? timeout = null)
    {
        _powerShellPath = powerShellPath
            ?? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        _timeout = timeout ?? TimeSpan.FromSeconds(60);
    }

    public async Task<IReadOnlyList<PackageRecord>> GetPackagesAsync(CancellationToken cancellationToken = default)
    {
        var output = await RunScriptAsync(PackageListingCommand, cancellationToken).ConfigureAwait(false);
        return ParseJson(output);
    }

    /// <summary>
    /// Runs a read-only PowerShell command with UTF-8 console output and returns its standard output decoded as UTF-8.
    /// </summary>
    internal async Task<string> RunScriptAsync(string command, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(_powerShellPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8WithoutBom,
            StandardErrorEncoding = Utf8WithoutBom,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(ConsoleEncodingPrelude + command);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Windows PowerShell did not start.");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_timeout);
        using var killOnCancel = timeoutCts.Token.Register(() => TryKill(process));

        var stdout = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeoutCts.Token);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Listing installed packages did not finish in time.");
        }

        var output = await stdout.ConfigureAwait(false);
        var error = (await stderr.ConfigureAwait(false)).Trim();
        if (process.ExitCode != 0)
        {
            var reason = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
            throw new InvalidOperationException(
                $"Windows PowerShell command failed with exit code {process.ExitCode}: {reason}");
        }

        return output;
    }

    /// <summary>Parses the JSON produced by the script: an array for several packages, a single object for one.</summary>
    internal static IReadOnlyList<PackageRecord> ParseJson(string json)
    {
        var records = new List<PackageRecord>();
        // Tolerate a byte order mark that a PowerShell console may emit before the JSON.
        json = json.TrimStart('﻿');
        if (string.IsNullOrWhiteSpace(json))
        {
            return records;
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                AddRecord(item, records);
            }
        }
        else
        {
            AddRecord(root, records);
        }

        return records;
    }

    private static void AddRecord(JsonElement item, List<PackageRecord> records)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var name = ReadString(item, "Name");
        var fullName = ReadString(item, "PackageFullName");
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(fullName))
        {
            return;
        }

        records.Add(new PackageRecord(
            name,
            ReadString(item, "Publisher") ?? string.Empty,
            ReadString(item, "PackageFamilyName") ?? string.Empty,
            fullName,
            ReadString(item, "InstallLocation") ?? string.Empty,
            ReadBool(item, "IsFramework"),
            ReadBool(item, "IsResourcePackage")));
    }

    private static string? ReadString(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool ReadBool(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited between the check and the kill.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Access was denied or the process is already gone; the wait then reports the outcome.
        }
    }
}
