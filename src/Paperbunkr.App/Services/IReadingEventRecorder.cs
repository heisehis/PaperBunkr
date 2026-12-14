using System;
using System.Collections.Generic;
using Paperbunkr.App.Services.History;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public interface IReadingEventRecorder
{
    void RecordOpened(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre);

    void RecordFinished(ReadingItemType itemType, int itemId, int? seriesId, string? publisher, string? primaryGenre, int? pagesRead);

    void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead);

    void UpdateSessionPages(ReadingItemType itemType, int itemId, int pagesRead, int? activeSeconds) =>
        UpdateSessionPages(itemType, itemId, pagesRead);

    void HideFromHistory(ReadingHistoryGroupKey? group)
    {
    }

    IReadOnlyList<int> VisibleHistoryEventIds(ReadingHistoryGroupKey? group) => Array.Empty<int>();

    void RestoreToHistory(IReadOnlyList<int> eventIds)
    {
    }

    event Action? ReadingEventRecorded;

    event Action<ReadingEvent>? ReadingFinished
    {
        add { }
        remove { }
    }
}
