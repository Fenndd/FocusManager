using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;

namespace FocusManager.Platform.Windows.Apps;

/// <summary>
/// Lists installed packages of the current user with the built-in <c>Get-AppxPackage</c> cmdlet in Windows PowerShell
/// (no installs, no changes). The output is JSON so no text parsing of table layouts is needed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PowerShellPackageSource : IPackageSource
{
    private const string Script =
        "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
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
        var startInfo = new ProcessStartInfo(_powerShellPath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(Script);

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
                $"Listing installed packages failed with exit code {process.ExitCode}: {reason}");
        }

        return ParseJson(output);
    }

    /// <summary>Parses the JSON produced by the script: an array for several packages, a single object for one.</summary>
    internal static IReadOnlyList<PackageRecord> ParseJson(string json)
    {
        var records = new List<PackageRecord>();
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
