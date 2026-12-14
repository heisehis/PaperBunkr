using System;
using System.Collections.Generic;
using System.Globalization;
using Paperbunkr.App.Services.History;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public enum HistoryTypeFilter
{
    All,
    Comics,
    Manga,
    Books,
}

public sealed record HistoryDayHeader(string Label, string CountText = "");

public enum HistoryTagKind
{
    None,
    Success,
    Warning,
}

public sealed class HistoryRowItem
{
    public HistoryRowItem(ReadingHistoryRow row, TimeZoneInfo timeZone)
    {
        Row = row;
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(row.LastReadUtc, DateTimeKind.Utc), timeZone);
        LocalDate = localTime.Date;

        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(row.ItemLabel))
        {
            parts.Add(row.ItemLabel);
        }

        if (!string.IsNullOrWhiteSpace(row.ProgressText))
        {
            parts.Add(row.ProgressText);
        }

        parts.Add(localTime.ToString("h:mm tt", CultureInfo.InvariantCulture));
        if (row.BookFormat == BookFormat.Pdf)
        {
            parts.Add("PDF");
        }

        Subtitle = string.Join(" · ", parts);

        (TagText, TagKind) = row switch
        {
            { IsInLibrary: false } => ("NO LONGER IN LIBRARY", HistoryTagKind.Warning),
            { IsCaughtUp: true } => ("CAUGHT UP", HistoryTagKind.Success),
            { IsFinished: true } => ("FINISHED", HistoryTagKind.Success),
            _ => ((string?)null, HistoryTagKind.None),
        };

        PlayTooltip = row.Action switch
        {
            ReadingHistoryAction.ReadNext => $"Read next: {row.TargetLabel}",
            ReadingHistoryAction.Resume when !string.IsNullOrWhiteSpace(row.TargetLabel) => $"Resume {row.TargetLabel}",
            ReadingHistoryAction.Resume => "Resume",
            _ => null,
        };
    }

    public ReadingHistoryRow Row { get; }

    public DateTime LocalDate { get; }

    public string Title => Row.Title;

    public string Subtitle { get; }

    public string? TagText { get; }

    public HistoryTagKind TagKind { get; }

    public bool HasTag => TagText is not null;

    public bool IsSuccessTag => TagKind == HistoryTagKind.Success;

    public bool IsWarningTag => TagKind == HistoryTagKind.Warning;

    public string? CoverKey => Row.CoverKey;

    public bool ShowIssueCover => Row.IsInLibrary && Row.ContentKind != ReadingHistoryContentKind.Book;

    public bool ShowBookCover => Row.IsInLibrary && Row.ContentKind == ReadingHistoryContentKind.Book;

    public bool IsGone => !Row.IsInLibrary;

    public bool ShowPlay => Row.Action is ReadingHistoryAction.Resume or ReadingHistoryAction.ReadNext;

    public bool ShowOpen => Row.Action == ReadingHistoryAction.Open;

    public string? PlayTooltip { get; }
}
