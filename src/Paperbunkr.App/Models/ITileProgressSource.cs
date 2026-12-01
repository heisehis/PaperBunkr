namespace Paperbunkr.App.Models;

public interface ITileProgressSource
{
    double ReadFraction { get; }

    bool IsFinished { get; }

    bool IsRightToLeft { get; }
}
