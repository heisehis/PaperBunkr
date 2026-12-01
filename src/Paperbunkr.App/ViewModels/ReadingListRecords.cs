namespace Paperbunkr.App.ViewModels;

public sealed record OverlapPartner(int ListId, string Name, int Shared, int OwnCount)
{
    public string MenuLabel => $"{Name} ({Shared} shared)";
}

public sealed record ReadingListMoveRequest(int ListId, int? FolderId);

public sealed record ReadingListExportRequest(int ListId, string Format);
