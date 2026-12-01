using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services.History;

public enum ReadingHistoryContentKind
{
    Comic,
    Manga,
    Book,
}

public enum ReadingHistoryAction
{
    None,

    Resume,

    ReadNext,

    Open,
}

public sealed record ReadingHistoryRow(
    ReadingHistoryGroupKey GroupKey,
    string Title,
    string? ItemLabel,
    DateTime LastReadUtc,
    string? CoverKey,
    ReadingHistoryContentKind ContentKind,
    bool IsInLibrary,
    bool IsFinished,
    bool IsCaughtUp,
    string? ProgressText,
    ReadingHistoryAction Action,
    int? TargetId,
    string? TargetLabel,
    BookFormat? BookFormat,
    int? DetailSeriesId,
    int? DetailBookId);
