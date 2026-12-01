using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public static class ReadingListCoverMosaic
{
    public const int GridSize = 4;

    public static IReadOnlyList<string> PickCoverKeys(IReadOnlyList<string> memberCoverKeys)
    {
        ArgumentNullException.ThrowIfNull(memberCoverKeys);

        return memberCoverKeys.Count switch
        {
            0 => Array.Empty<string>(),
            1 or 2 => new[] { memberCoverKeys[0] },
            3 => new[] { memberCoverKeys[0], memberCoverKeys[1], memberCoverKeys[2], memberCoverKeys[0] },
            _ => new[] { memberCoverKeys[0], memberCoverKeys[1], memberCoverKeys[2], memberCoverKeys[3] },
        };
    }
}
