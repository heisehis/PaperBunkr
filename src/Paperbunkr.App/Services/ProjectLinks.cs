namespace Paperbunkr.App.Services;

public static class ProjectLinks
{
    public const string Repository = "https://github.com/heisehis/PaperBunkr";
    public const string Wiki = Repository + "/wiki";
    public const string NewIssue = Repository + "/issues/new/choose";
    public const string Releases = Repository + "/releases";
    public const string Telegram = "https://t.me/Paperbunkr";
    public const string TwitterX = "https://x.com/Ehis_II";
    public const string Discussions = Repository + "/discussions";

    public const string GcdDataRepository = "https://github.com/heisehis/paperbunkr-gcd-data";

    public static string ReleaseNotes(string version) => $"{Releases}/tag/v{version.TrimStart('v', 'V')}";
}
