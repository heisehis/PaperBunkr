using System.Collections.Generic;
using System.IO;
using System.Linq;
using cYo.Common.Win32;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class RevealInExplorerHelper
{
    public static bool RevealIssue(Issue issue, IActivityService? activity = null)
    {
        string? path = ResolveIssueFilePath(issue);
        return path is not null && RevealFile(path, activity);
    }

    public static void RevealIssues(IEnumerable<Issue> issues, IActivityService? activity = null)
    {
        var missing = new List<string>();
        foreach (var folder in ResolveUniqueFolders(issues))
        {
            if (Directory.Exists(folder))
            {
                FileExplorer.OpenFolder(folder);
            }
            else
            {
                missing.Add(folder);
            }
        }

        if (missing.Count == 1)
        {
            RaiseNotFound(activity, missing[0], isFolder: true);
        }
        else if (missing.Count > 1)
        {
            activity?.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Warning,
                Title = "Folders not found",
                Detail = $"{missing.Count} of the selected issues' folders no longer exist. They may have been moved, renamed or deleted.",
                ActionLabel = "Library Health",
                ActionLink = new ActivityLink(ActivityLinkKind.Preferences, LibraryHealthFilesPayload),
                DedupeKey = "reveal-not-found:multiple",
            });
        }
    }

    public static bool RevealSeries(Series series, IActivityService? activity = null)
    {
        string? folder = ResolveSeriesFolder(series);
        if (folder is null)
        {
            return false;
        }

        if (!Directory.Exists(folder))
        {
            RaiseNotFound(activity, folder, isFolder: true);
            return false;
        }

        return FileExplorer.OpenFolder(folder);
    }

    public static bool RevealBook(Book book, IActivityService? activity = null)
    {
        string? path = ResolveBookFilePath(book);
        return path is not null && RevealFile(path, activity);
    }

    private const string LibraryHealthFilesPayload = "LibraryHealth/Files";

    private static bool RevealFile(string path, IActivityService? activity)
    {
        if (!File.Exists(path))
        {
            RaiseNotFound(activity, path, isFolder: false);
            return false;
        }

        return FileExplorer.OpenFolderAndSelect(path);
    }

    private static void RaiseNotFound(IActivityService? activity, string path, bool isFolder)
    {
        activity?.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Warning,
            Title = isFolder ? "Folder not found" : "File not found",
            Detail = isFolder
                ? $"{path} no longer exists. It may have been moved, renamed or deleted."
                : $"{Path.GetFileName(path)} is no longer in {Path.GetDirectoryName(path)}. It may have been moved, renamed or deleted.",
            ActionLabel = "Library Health",
            ActionLink = new ActivityLink(ActivityLinkKind.Preferences, LibraryHealthFilesPayload),
            DedupeKey = $"reveal-not-found:{path}",
        });
    }

    internal static string? ResolveIssueFilePath(Issue issue) =>
        string.IsNullOrEmpty(issue.FilePath) ? null : issue.FilePath;

    internal static string? ResolveBookFilePath(Book book) =>
        string.IsNullOrEmpty(book.FilePath) ? null : book.FilePath;

    internal static IReadOnlyList<string> ResolveUniqueFolders(IEnumerable<Issue> issues) =>
        issues
            .Where(i => !string.IsNullOrEmpty(i.FilePath))
            .Select(i => Path.GetDirectoryName(i.FilePath))
            .Where(f => !string.IsNullOrEmpty(f))
            .Distinct()
            .Select(f => f!)
            .ToList();

    internal static string? ResolveSeriesFolder(Series series)
    {
        var firstWithFile = series.Issues
            .OrderByNumber()
            .FirstOrDefault(i => !string.IsNullOrEmpty(i.FilePath));

        if (firstWithFile is null)
        {
            return null;
        }

        string? folder = Path.GetDirectoryName(firstWithFile.FilePath);
        return string.IsNullOrEmpty(folder) ? null : folder;
    }
}
