using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services.Sharing;

public static class NetworkProfileProbe
{
    private const string Command = "Get-NetConnectionProfile | ForEach-Object { $_.Name + '|' + $_.NetworkCategory }";

    public static IReadOnlyList<string> ParsePublicNetworks(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return Array.Empty<string>();
        }

        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Select(line => line.LastIndexOf('|') is int bar and > 0 ? (Name: line[..bar].Trim(), Category: line[(bar + 1)..].Trim()) : default)
            .Where(x => !string.IsNullOrEmpty(x.Name) && x.Category.Equals("Public", StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? WarningFor(IReadOnlyList<string> publicNetworks) => publicNetworks.Count == 0
        ? null
        : $"Windows treats {(publicNetworks.Count == 1 ? "this network" : "these networks")} as Public: {string.Join(", ", publicNetworks)}. " +
          "Windows Firewall blocks sharing on Public networks, so other computers won't be able to connect - and if it didn't, strangers on " +
          "that network could see your library's name and try your password. If this is your home or office network, switch it to Private " +
          "in Windows network settings.";

    public static async Task<IReadOnlyList<string>> GetPublicNetworksAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Array.Empty<string>();
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -Command \"{Command}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (process is null)
            {
                return Array.Empty<string>();
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(8));
            Task<string> read = process.StandardOutput.ReadToEndAsync(cts.Token);
            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                return ParsePublicNetworks(await read.ConfigureAwait(false));
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception) { }
                return Array.Empty<string>();
            }
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }
}
