using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public enum PullListState
{
    InLibrary,

    Wanted,

    Following,

    OutLater,
}

public sealed record HomePullListItem(string Title, string? Subtitle, string? CoverUrl, PullListState State = PullListState.Following, string? StateLabel = null);

public sealed record HomePullListCard(string Title, string? Subtitle, RemoteCoverSource Cover, PullListState State = PullListState.Following, string? StateLabel = null)
{
    public bool HasSubtitle => !string.IsNullOrEmpty(Subtitle);

    public bool IsInLibrary => State == PullListState.InLibrary;

    public bool IsWanted => State == PullListState.Wanted;

    public bool IsFollowing => State == PullListState.Following;

    public bool IsOutLater => State == PullListState.OutLater;
}
