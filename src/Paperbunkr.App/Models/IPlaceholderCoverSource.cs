namespace Paperbunkr.App.Models;

public interface IPlaceholderCoverSource
{
    string? CoverTitle { get; }

    bool IsCoverFileMissing => false;
}
