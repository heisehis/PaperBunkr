using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.SmartLists;

internal static class SeriesSmartListCatalog
{
    public static readonly IReadOnlyDictionary<SmartListField, SmartListFieldDefinition> Definitions =
        new Dictionary<SmartListField, SmartListFieldDefinition>
        {
            [SmartListField.SeriesName] = new(SmartListField.SeriesName, "Name", SmartListDataType.Text),
            [SmartListField.SeriesSortName] = new(SmartListField.SeriesSortName, "Sort Name", SmartListDataType.Text),
            [SmartListField.Genre] = new(SmartListField.Genre, "Genre", SmartListDataType.Text),
            [SmartListField.Publisher] = new(SmartListField.Publisher, "Publisher", SmartListDataType.Text),
            [SmartListField.ContentType] = new(SmartListField.ContentType, "Content Type", SmartListDataType.Text),
            [SmartListField.ReadingMode] = new(SmartListField.ReadingMode, "Reading Mode", SmartListDataType.Text),
            [SmartListField.SeriesComplete] = new(SmartListField.SeriesComplete, "Series Complete", SmartListDataType.Toggle),
            [SmartListField.SeriesStatus] = new(SmartListField.SeriesStatus, "Status", SmartListDataType.Text),
            [SmartListField.ReadingStatus] = new(SmartListField.ReadingStatus, "Reading Status", SmartListDataType.Text),
            [SmartListField.Continuity] = new(SmartListField.Continuity, "Continuity", SmartListDataType.Text),

            [SmartListField.UnreadCount] = new(SmartListField.UnreadCount, "Unread Issues", SmartListDataType.Number),
            [SmartListField.ReadCount] = new(SmartListField.ReadCount, "Read Issues", SmartListDataType.Number),
            [SmartListField.DaysSinceLastRead] = new(SmartListField.DaysSinceLastRead, "Days Since Last Read", SmartListDataType.Number),
        };

    public static bool IsProgressField(SmartListField field) =>
        field is SmartListField.UnreadCount or SmartListField.ReadCount or SmartListField.DaysSinceLastRead;

    public static float? ProgressValue(SmartListField field, SeriesProgress progress, DateTime nowUtc) => field switch
    {
        SmartListField.UnreadCount => progress.UnreadCount,
        SmartListField.ReadCount => progress.ReadCount,
        SmartListField.DaysSinceLastRead => progress.DaysSinceLastRead(nowUtc),
        _ => null,
    };

    public static readonly IReadOnlyDictionary<SmartListField, Func<Series, string>> TextSelectors =
        new Dictionary<SmartListField, Func<Series, string>>
        {
            [SmartListField.SeriesName] = s => s.Name,
            [SmartListField.SeriesSortName] = s => s.SortName ?? string.Empty,
            [SmartListField.Genre] = s => s.Genre ?? string.Empty,
            [SmartListField.Publisher] = s => s.Publisher ?? string.Empty,
            [SmartListField.ContentType] = s => s.ContentType.ToString(),
            [SmartListField.ReadingMode] = s => s.ReadingMode.ToString(),
            [SmartListField.SeriesStatus] = s => s.Status.ToString(),
            [SmartListField.ReadingStatus] = s => s.ReadingStatus.ToString(),
            [SmartListField.Continuity] = s => string.Join("; ", s.ContinuityMemberships.Select(m => m.Continuity.Name)),
        };

    public static readonly IReadOnlyDictionary<SmartListField, Func<Series, bool>> ToggleSelectors =
        new Dictionary<SmartListField, Func<Series, bool>>
        {
            [SmartListField.SeriesComplete] = s => s.IsComplete,
        };
}
