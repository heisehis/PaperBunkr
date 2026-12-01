using System;

namespace Paperbunkr.App.Services.Reader;

public static class PageSkipStepper
{
    public static int? Resolve(int landing, int direction, int pageCount, Func<int, bool> isSkippable)
    {
        if (direction is not (1 or -1))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), "Direction must be +1 or -1.");
        }

        for (int page = landing; page >= 0 && page < pageCount; page += direction)
        {
            if (!isSkippable(page))
            {
                return page;
            }
        }

        return null;
    }
}
