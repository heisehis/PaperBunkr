using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using cYo.Projects.ComicRack.Engine;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.App.Services;

public enum MetadataWriteBackResult
{
    Success,

    SuccessWithoutMetronInfo,

    SkippedMissingFile,

    SkippedUnsupportedFormat,

    SkippedReadOnly,

    Failed,

    SkippedAlreadyCurrent,

    SkippedExternalModification,

    SkippedSyncDisabled,
}

public readonly record struct MetadataWriteBackOutcome(MetadataWriteBackResult Result, string? FileName, string? ErrorMessage)
{
    public bool IsSkip => Result is MetadataWriteBackResult.SkippedMissingFile
        or MetadataWriteBackResult.SkippedUnsupportedFormat
        or MetadataWriteBackResult.SkippedReadOnly
        or MetadataWriteBackResult.SkippedAlreadyCurrent
        or MetadataWriteBackResult.SkippedExternalModification
        or MetadataWriteBackResult.SkippedSyncDisabled;
}

public class MetadataFileWriteBackService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public MetadataFileWriteBackService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal MetadataFileWriteBackService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public Task<MetadataWriteBackOutcome> WriteAsync(int issueId, bool includeSidecar, CancellationToken ct = default) =>
        WriteAsync(issueId, includeSidecar, includeMetronInfo: false, ct);

    public Task<MetadataWriteBackOutcome> WriteAsync(int issueId, bool includeSidecar, bool includeMetronInfo, CancellationToken ct = default) =>
        WriteAsync(issueId, includeSidecar, includeMetronInfo, force: false, ct);

    public Task<MetadataWriteBackOutcome> WriteAsync(int issueId, bool includeSidecar, bool includeMetronInfo, bool force, CancellationToken ct = default)
    {
        return Task.Run(() => Write(issueId, includeSidecar, includeMetronInfo, force, ct), ct);
    }

    public static string ComputeFingerprint(Issue issue, bool includeSidecar, bool includeMetronInfo, IReadOnlyCollection<IssuePage>? pages = null)
    {
        var info = new ComicInfo();
        IssueToComicInfoMapper.Apply(issue, info);
        ApplyMangaFallbacks(issue, info);
        IssuePageToComicInfoMapper.Apply(pages ?? Array.Empty<IssuePage>(), info);
        if (issue.PageCount is int pageCount && pageCount > 0)
        {
            info.PageCount = pageCount;
        }

        using var hash = SHA256.Create();
        byte[] infoBytes = info.ToArray();
        hash.TransformBlock(infoBytes, 0, infoBytes.Length, null, 0);
        if (includeSidecar)
        {
            byte[] sidecar = PaperbunkrSidecar.FromIssue(issue).ToJsonBytes();
            hash.TransformBlock(sidecar, 0, sidecar.Length, null, 0);
        }

        byte[] flags = { (byte)(includeSidecar ? 1 : 0), (byte)(includeMetronInfo ? 1 : 0) };
        hash.TransformFinalBlock(flags, 0, flags.Length);
        return Convert.ToHexString(hash.Hash!);
    }

    private static void ApplyMangaFallbacks(Issue issue, ComicInfo info)
    {
        if (IsMangaChapter(issue) && string.IsNullOrWhiteSpace(issue.Summary) && !string.IsNullOrWhiteSpace(issue.Series!.Summary))
        {
            info.Summary = issue.Series.Summary!;
        }
    }

    private static bool IsMangaChapter(Issue issue) => issue.Series is not null && MangaInheritedFields.IsMangaFamily(issue.Series.ContentType);

    public static string? FileStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? $"{info.Length}:{info.LastWriteTimeUtc.Ticks}" : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void Record(PaperbunkrDbContext context, Issue issue, EmbeddedSyncState state, string? message = null, bool? dirty = null)
    {
        if (!IsMangaChapter(issue))
        {
            return;
        }

        issue.EmbeddedSyncState = state;
        issue.EmbeddedSyncMessage = message;
        if (dirty is bool value)
        {
            issue.EmbeddedDirty = value;
        }

        try
        {
            context.SaveChanges();
        }
        catch (Exception)
        {
        }
    }

    private MetadataWriteBackOutcome Write(int issueId, bool includeSidecar, bool includeMetronInfo, bool force, CancellationToken ct)
    {
        using var context = _contextFactory();
        var issue = context.Issues
            .Include(i => i.Series)
            .Include(i => i.Tags)
            .Include(i => i.MetadataProposals)
            .AsSplitQuery()
            .FirstOrDefault(i => i.Id == issueId);
        var pages = context.IssuePages.AsNoTracking().Where(p => p.IssueId == issueId).ToList();

        if (issue is null || issue.IsPlaceholder || string.IsNullOrWhiteSpace(issue.FilePath))
        {
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedMissingFile, null, null);
        }

        string path = issue.FilePath!;
        string fileName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        bool manga = IsMangaChapter(issue);

        if (manga && !force && !issue.Series!.EmbeddedSyncEnabled)
        {
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedSyncDisabled, fileName, null);
        }

        bool isFolder = Directory.Exists(path);
        if (!isFolder && !File.Exists(path))
        {
            Record(context, issue, EmbeddedSyncState.SkippedMissingFile, "The file is not on disk.", dirty: false);
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedMissingFile, fileName, null);
        }

        bool isCbz = !isFolder && Path.GetExtension(path).Equals(".cbz", StringComparison.OrdinalIgnoreCase);
        if (!isFolder && !isCbz)
        {
            Record(context, issue, EmbeddedSyncState.UnsupportedFormat, "This format cannot be written to; its metadata is kept in the library only.", dirty: false);
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedUnsupportedFormat, fileName, null);
        }

        if (!isFolder && new FileInfo(path).IsReadOnly)
        {
            Record(context, issue, EmbeddedSyncState.SkippedReadOnly, "The file is read-only.");
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedReadOnly, fileName, null);
        }

        if (manga && !force)
        {
            string? stampNow = isFolder ? null : FileStamp(path);
            if (!isFolder && issue.EmbeddedFileStamp is not null && stampNow != issue.EmbeddedFileStamp)
            {
                Record(context, issue, EmbeddedSyncState.ConflictExternalModification, "The file was changed outside Paperbunkr after it was last written. Choose Write anyway to replace it.");
                return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedExternalModification, fileName, null);
            }

            if (issue.EmbeddedFingerprint is not null && issue.EmbeddedFingerprint == ComputeFingerprint(issue, includeSidecar, includeMetronInfo, pages) && (isFolder || stampNow == issue.EmbeddedFileStamp))
            {
                Record(context, issue, EmbeddedSyncState.Synced, dirty: false);
                return new MetadataWriteBackOutcome(MetadataWriteBackResult.SkippedAlreadyCurrent, fileName, null);
            }
        }

        ct.ThrowIfCancellationRequested();

        FileWriteBackCoordinator.Suppress(path, TimeSpan.FromSeconds(15));

        try
        {
            var info = EmbeddedComicInfoReader.TryRead(path) ?? new ComicInfo();
            IssueToComicInfoMapper.Apply(issue, info);
            ApplyMangaFallbacks(issue, info);
            IssuePageToComicInfoMapper.Apply(pages, info);

            if (issue.PageCount is int pageCount && pageCount > 0)
            {
                info.PageCount = pageCount;
            }

            var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["ComicInfo.xml"] = info.ToArray(),
            };
            if (includeSidecar)
            {
                entries["paperbunkr.json"] = PaperbunkrSidecar.FromIssue(issue).ToJsonBytes();
            }

            string? metronInfoError = null;
            if (includeMetronInfo)
            {
                try
                {
                    var metron = ReadExistingMetronInfo(path, isFolder) ?? new MetronInfo();
                    IssueToMetronInfoMapper.Apply(issue, metron, MetronIdContext.FromDatabase(context, issue));
                    entries["MetronInfo.xml"] = metron.ToArray();
                }
                catch (Exception ex)
                {
                    metronInfoError = ex.Message;
                }
            }

            var written = metronInfoError is null
                ? new MetadataWriteBackOutcome(MetadataWriteBackResult.Success, fileName, null)
                : new MetadataWriteBackOutcome(MetadataWriteBackResult.SuccessWithoutMetronInfo, fileName, metronInfoError);

            if (isFolder)
            {
                foreach (var entry in entries)
                {
                    string entryPath = Path.Combine(path, entry.Key);
                    FileWriteBackCoordinator.Suppress(entryPath, TimeSpan.FromSeconds(15));
                    File.WriteAllBytes(entryPath, entry.Value);
                }

                if (manga)
                {
                    issue.EmbeddedFingerprint = ComputeFingerprint(issue, includeSidecar, includeMetronInfo, pages);
                    issue.EmbeddedFileStamp = null;
                    issue.EmbeddedSyncState = EmbeddedSyncState.Synced;
                    issue.EmbeddedSyncMessage = null;
                    issue.EmbeddedDirty = false;
                    context.SaveChanges();
                }

                return written;
            }

            using (FileWriteBackCoordinator.BeginWrite(path))
            {
                UpdateZipEntries(path, entries);
            }

            bool statsChanged = Paperbunkr.Data.Library.IssueFileStats.TryApply(issue);
            if (manga)
            {
                issue.EmbeddedFingerprint = ComputeFingerprint(issue, includeSidecar, includeMetronInfo, pages);
                issue.EmbeddedFileStamp = FileStamp(path);
                issue.EmbeddedSyncState = EmbeddedSyncState.Synced;
                issue.EmbeddedSyncMessage = metronInfoError;
                issue.EmbeddedDirty = false;
            }

            if (statsChanged || manga)
            {
                context.SaveChanges();
            }

            return written;
        }
        catch (Exception ex)
        {
            Record(context, issue, EmbeddedSyncState.RetryScheduled, ex.Message);
            return new MetadataWriteBackOutcome(MetadataWriteBackResult.Failed, fileName, ex.Message);
        }
    }

    public void MarkNeedsAttention(int issueId, string? message)
    {
        using var context = _contextFactory();
        var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
        if (issue is not null)
        {
            Record(context, issue, EmbeddedSyncState.NeedsAttention, message);
        }
    }

    private static MetronInfo? ReadExistingMetronInfo(string path, bool isFolder)
    {
        if (isFolder)
        {
            string entryPath = Path.Combine(path, "MetronInfo.xml");
            if (!File.Exists(entryPath))
            {
                return null;
            }

            using var file = File.OpenRead(entryPath);
            return MetronInfo.TryRead(file);
        }

        using var zip = ZipFile.OpenRead(path);
        var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, "MetronInfo.xml", StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return null;
        }

        using var stream = entry.Open();
        return MetronInfo.TryRead(stream);
    }

    private static void UpdateZipEntries(string path, IReadOnlyDictionary<string, byte[]> entries)
    {
        string tempPath = path + ".pbwrite-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.Copy(path, tempPath, overwrite: true);

            using (var zip = ZipFile.Open(tempPath, ZipArchiveMode.Update))
            {
                foreach (string name in entries.Keys)
                {
                    foreach (var existing in zip.Entries
                        .Where(e => string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase))
                        .ToList())
                    {
                        existing.Delete();
                    }

                    var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using var stream = entry.Open();
                    stream.Write(entries[name], 0, entries[name].Length);
                }
            }

            if (!File.Exists(path))
            {
                throw new IOException($"'{Path.GetFileName(path)}' was moved or removed while its metadata was being written.");
            }

            File.Replace(tempPath, path, destinationBackupFileName: null);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
