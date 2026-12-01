namespace Paperbunkr.App.Models;

public interface ISpineSource
{
    double SpineWidth { get; }

    double SpineHeight { get; }

    string SpineTitle { get; }

    string? SpineNumber { get; }

    bool IsSpineGhost => false;
}
