using Avalonia.Media;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Models;

public sealed class HomeResumeCard
{
    public HomeContinueReadingCard? Comic { get; init; }

    public HomeBookCard? Book { get; init; }

    public bool IsBook => Book is not null;

    public string ActionLabel => Comic is not null || ProgressFraction > 0 ? "Resume" : "Read";

    public string Title => Book?.Title ?? Comic?.Series.Name ?? string.Empty;

    public string? Badge => Comic?.ResumeIssueBadge;

    public string? Meta => Book is not null ? Book.Author : Comic?.TimeLeft;

    public bool ShowProgress => Comic is not null || Book?.ShowProgress == true;

    public double ProgressFraction => Comic?.ResumeProgressFraction ?? Book?.ProgressFraction ?? 0;

    public int ResumeIssueId => Comic?.ResumeIssueId ?? 0;

    public double ResumeProgressFraction => ProgressFraction;

    public IImage? CoverImage => Book is { } book
        ? (book.CoverKey is string bookKey ? BookCoverImageCache.Get(bookKey) : null)
        : (Comic?.Series.CoverKey is string key ? CoverImageCache.Get(key) : null);
}
