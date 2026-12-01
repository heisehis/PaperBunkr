namespace Paperbunkr.Plugins;

public static class PluginNetworkHosts
{
    public static IReadOnlyList<string>? Parse(PluginManifest manifest, out string? error)
    {
        error = null;
        if (manifest.Network is not { Count: > 0 } entries)
        {
            return null;
        }

        var hosts = new List<string>();
        foreach (NetworkHostManifestEntry entry in entries)
        {
            string name = entry.Name?.Trim().ToLowerInvariant() ?? string.Empty;
            string bare = name.StartsWith("*.", StringComparison.Ordinal) ? name[2..] : name;
            if (bare.Length == 0 || bare.Contains('*') || bare.Contains('/') || bare.Contains(':') || Uri.CheckHostName(bare) == UriHostNameType.Unknown)
            {
                error = $"'{entry.Name}' isn't a host name (write api.example.com or *.example.com - no scheme, path or port)";
                return null;
            }

            if (!hosts.Contains(name))
            {
                hosts.Add(name);
            }
        }

        return hosts;
    }

    public static bool Allows(IReadOnlyList<string> declared, string host)
    {
        string h = host.Trim().TrimEnd('.').ToLowerInvariant();
        foreach (string entry in declared)
        {
            if (entry.StartsWith("*.", StringComparison.Ordinal))
            {
                string domain = entry[2..];
                if (h == domain || h.EndsWith("." + domain, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            else if (h == entry)
            {
                return true;
            }
        }

        return false;
    }

    public static string Describe(IReadOnlyList<string>? declared) =>
        declared is { Count: > 0 } ? "Declared network access: " + string.Join(", ", declared) : "No network access declared";
}
