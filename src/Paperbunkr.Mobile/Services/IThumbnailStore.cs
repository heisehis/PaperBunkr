namespace Paperbunkr.Mobile.Services;

public interface IThumbnailStore
{
    long BudgetBytes { get; }

    long SizeOnDisk();

    Task<int> ClearAsync();
}
