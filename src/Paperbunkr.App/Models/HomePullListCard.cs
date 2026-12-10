using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public sealed record HomePullListItem(string Title, string? Subtitle, string? CoverUrl);

public sealed record HomePullListCard(string Title, string? Subtitle, RemoteCoverSource Cover)
{
    public bool HasSubtitle => !string.IsNullOrEmpty(Subtitle);
}
