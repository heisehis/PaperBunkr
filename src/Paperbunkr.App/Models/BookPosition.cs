namespace Paperbunkr.App.Models;

public readonly record struct BookPosition(int ChapterIndex, string? BlockId = null, double ProgressionFraction = 0)
{
    public static readonly BookPosition Start = new(0);
}
