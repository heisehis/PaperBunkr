using System.Globalization;

namespace Paperbunkr.Plugins;

public static class PluginApi
{
    public static readonly Version Current = new(4, 5);
}

public enum PluginApiCompatibilityKind
{
    Compatible,

    MajorMismatch,

    Malformed,
}

public sealed record PluginApiCompatibility(PluginApiCompatibilityKind Kind, Version? Declared, string? Reason)
{
    public bool IsBlocked => Kind != PluginApiCompatibilityKind.Compatible;

    public static PluginApiCompatibility Evaluate(string? requiresApi, Version host)
    {
        if (requiresApi is null)
        {
            return new PluginApiCompatibility(PluginApiCompatibilityKind.Compatible, null, null);
        }

        if (!TryParse(requiresApi, out Version declared))
        {
            return new PluginApiCompatibility(
                PluginApiCompatibilityKind.Malformed,
                null,
                $"plugin declares an invalid requiresApi '{requiresApi}' (expected \"N\" or \"N.M\", e.g. \"4.1\")");
        }

        if (declared.Major != host.Major)
        {
            return new PluginApiCompatibility(
                PluginApiCompatibilityKind.MajorMismatch,
                declared,
                $"plugin requires API {Format(declared)}, this app provides {Format(host)} (major version mismatch)");
        }

        return new PluginApiCompatibility(PluginApiCompatibilityKind.Compatible, declared, null);
    }

    public static string? FailureHint(Version? declared, Version host, bool driftShapedFailure)
    {
        if (declared is null)
        {
            return driftShapedFailure
                ? $"plugin declares no requiresApi; if it uses API members added after {Format(new Version(host.Major, 0))}, declare one (this app provides {Format(host)})"
                : null;
        }

        return declared.Minor > host.Minor
            ? $"plugin declares API {Format(declared)}, this app provides {Format(host)}"
            : null;
    }

    private static bool TryParse(string text, out Version version)
    {
        version = new Version(0, 0);
        string[] parts = text.Trim().Split('.');
        if (parts.Length is < 1 or > 2)
        {
            return false;
        }

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major))
        {
            return false;
        }

        int minor = 0;
        if (parts.Length == 2 && !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor))
        {
            return false;
        }

        version = new Version(major, minor);
        return true;
    }

    private static string Format(Version version) => $"{version.Major}.{version.Minor}";
}
