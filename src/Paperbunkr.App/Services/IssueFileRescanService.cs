using System;
using System.IO;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Services;

public enum IssueRescanOutcome
{
    Updated,

    NoEmbeddedInfo,

    Failed,
}

public static class IssueFileRescanService
{
    public static IssueRescanOutcome Rescan(Issue issue)
    {
        string? path = issue.FilePath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return IssueRescanOutcome.Failed;
        }

        try
        {
            issue.FileSize = new FileInfo(path).Length;
            var info = EmbeddedComicInfoReader.TryRead(path);
            var sidecar = EmbeddedSidecarReader.TryRead(path);
            if (info is null && sidecar is null)
            {
                return IssueRescanOutcome.NoEmbeddedInfo;
            }

            if (info is not null)
            {
                CeLibraryMigrator.MapStoryFields(info, issue);
            }

            sidecar?.ApplyTo(issue);
            return IssueRescanOutcome.Updated;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return IssueRescanOutcome.Failed;
        }
    }
}
