using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public static class BookSpineWidth
{
    public static double For(int? characterCount, BookFormat format)
    {
        if (format == BookFormat.Pdf || characterCount is not > 0)
        {
            return SpineMetrics.WidthForPages(null);
        }

        return SpineMetrics.WidthForPages(ReadingPageMath.EstimatePagesFromChars(characterCount.Value));
    }
}
