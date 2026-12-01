namespace Paperbunkr.Mobile.Services;

/// <summary>What Settings > Storage needs from the thumbnail cache (the library view model implements it, so clearing also
/// resets the covers on screen and queues them to be made again).</summary>
public interface IThumbnailStore
{
    long BudgetBytes { get; }

    long SizeOnDisk();

    /// <returns>How many thumbnail files were deleted.</returns>
    Task<int> ClearAsync();
}
