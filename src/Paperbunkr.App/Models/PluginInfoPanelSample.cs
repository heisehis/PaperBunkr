using System.Text.RegularExpressions;

namespace Paperbunkr.App.Models;

public sealed class PluginInfoPanelSample
{
    public required string CommandName { get; init; }
    public required string Text { get; init; }

    private static readonly Regex TagRegex = new("<[^>]+>", RegexOptions.Compiled);

    public static string RenderText(string? raw, bool isHtml)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        return isHtml ? TagRegex.Replace(raw, string.Empty).Trim() : raw;
    }
}
