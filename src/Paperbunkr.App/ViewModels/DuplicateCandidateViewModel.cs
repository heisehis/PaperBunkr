using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class DuplicateCandidateViewModel : ViewModelBase
{
    public DuplicateCandidateViewModel(Issue issue, string groupKey)
    {
        IssueId = issue.Id;
        GroupKey = groupKey;
        FileName = string.IsNullOrEmpty(issue.FilePath) ? "(no file)" : Path.GetFileName(issue.FilePath);
        SizeLabel = FormatFileSize(issue.FileSize);
        DateLabel = issue.AddedTime?.ToString("MMM d") ?? string.Empty;
    }

    public int IssueId { get; }

    public string GroupKey { get; }

    public string FileName { get; }

    public string SizeLabel { get; }

    public string DateLabel { get; }

    [ObservableProperty]
    private bool _isKeep;

    public bool IsRecommended { get; init; }

    public string? RecommendedReason { get; init; }

    private static string FormatFileSize(long? bytes)
    {
        if (bytes is not { } b || b < 0)
        {
            return string.Empty;
        }

        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double size = b;
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.#} {units[unit]}";
    }
}
