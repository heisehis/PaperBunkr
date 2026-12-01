using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrApplication : IApplication
{
    private const int IconSize = 64;

    private readonly MainViewModel _main;

    public PaperbunkrApplication(MainViewModel main) => _main = main;

    public string ProductVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

    public void Restart()
    {
        DiagnosticsService.LogMilestone("Restart requested by a plugin command.");
    }

    public void ScanFolders()
    {
        _ = new LibraryFolderScanner().ScanAllAsync(new Progress<(int Done, int Total)>());
    }

    public IEnumerable<Issue> GetLibraryBooks()
    {
        using var context = PaperbunkrDb.CreateContext();
        return IncludePluginRelations(context.Issues).ToList();
    }

    public Issue? GetBook(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        return IncludePluginRelations(context.Issues).FirstOrDefault(i => i.Id == issueId);
    }

    private static IQueryable<Issue> IncludePluginRelations(IQueryable<Issue> issues) => issues
        .Include(i => i.Series)
        .Include(i => i.Tags)
        .Include(i => i.CustomValues)
        .Include(i => i.MetadataProposals)
        .Include(i => i.Bookmarks);

    public bool RemoveBook(Issue issue)
    {
        using var context = PaperbunkrDb.CreateContext();
        var tracked = context.Issues.Find(issue.Id);
        if (tracked is null)
        {
            return false;
        }

        LibraryDeletionHelper.RemoveIssue(context, tracked);
        context.SaveChanges();
        return true;
    }

    public bool SetCustomBookThumbnail(Issue issue, byte[] imageBytes)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"paperbunkr-plugin-cover-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(tempPath, imageBytes);
            return new CoverThumbnailService().TrySetCustomCover(issue.Id, tempPath);
        }
        finally
        {
            try { File.Delete(tempPath); } catch (IOException) { }
        }
    }

    public byte[]? GetComicPage(Issue issue, int page)
    {
        if (issue.FilePath is null)
        {
            return null;
        }

        using Bitmap? bitmap = Services.PageDecodeCore.DecodeSinglePage(issue.FilePath, page);
        if (bitmap is null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }

    public byte[]? GetComicThumbnail(Issue issue)
    {
        string stem = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize);
        string path = CoverThumbnailPaths.GetCachePath(stem);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    public async Task<string?> ReadInternetAsync(string url)
    {
        using var client = new HttpClient();
        try
        {
            return await client.GetStringAsync(url).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public int AskQuestion(string question, string buttonText, string optionText)
    {
        int answer = -1;
        var frame = new DispatcherFrame();

        async Task RunAsync()
        {
            answer = await _main.Dialogs.ShowAsync(new ConfirmDialogRequest(question,
                PrimaryLabel: buttonText,
                SecondaryLabel: string.IsNullOrEmpty(optionText) ? null : optionText));
            frame.Continue = false;
        }

        _ = RunAsync();
        Dispatcher.UIThread.PushFrame(frame);

        if (answer == 0 && Paperbunkr.Plugins.PluginInvocationContext.Current is { RequiresWriteConfirmation: true } ctx)
        {
            ctx.WritesConfirmed = true;
        }

        return answer;
    }

    public void ShowComicInfo(IEnumerable<Issue> books)
    {
    }

    public int GetOrCreateSeriesId(string seriesName)
    {
        using var context = PaperbunkrDb.CreateContext();
        string normalized = seriesName.ToLowerInvariant();
        var existing = context.Series.FirstOrDefault(s => s.Name.ToLower() == normalized);
        if (existing is not null)
        {
            return existing.Id;
        }

        var series = new Series { Name = seriesName };
        context.Series.Add(series);
        context.SaveChanges();
        return series.Id;
    }

    public Issue? AddNewBook(int seriesId, bool showDialog)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issue = new Issue { SeriesId = seriesId, AddedTime = DateTime.UtcNow };
        context.Issues.Add(issue);
        context.SaveChanges();

        if (showDialog)
        {
            _main.OpenIssuePropertiesForPlugin(issue.Id, seriesId, deleteIfUnedited: true);
        }

        return GetBook(issue.Id);
    }

    public byte[]? GetComicPublisherIcon(Issue issue) =>
        RasterizeMark(MarkResolver.Instance.ResolvePublisher(issue.Publisher, issue.EffectiveYear(), issue.Month));

    public byte[]? GetComicImprintIcon(Issue issue)
    {
        int? year = issue.EffectiveYear();
        var imprintMark = MarkResolver.Instance.ResolvePublisher(issue.Imprint, year, issue.Month);
        return imprintMark.Kind is MarkKind.SvgAsset or MarkKind.Flag or MarkKind.Raster
            ? RasterizeMark(imprintMark)
            : RasterizeMark(MarkResolver.Instance.ResolvePublisher(issue.Publisher, year, issue.Month));
    }

    public byte[]? GetComicAgeRatingIcon(Issue issue) => RasterizeMark(MarkResolver.Instance.ResolveAgeRating(issue.AgeRating));

    public byte[]? GetComicFormatIcon(Issue issue) => RasterizeMark(MarkResolver.Instance.ResolveFormat(issue.Format));

    private static byte[]? RasterizeMark(MarkSpec spec)
    {
        if (spec is { Kind: MarkKind.Raster, AssetPath: { } rasterPath })
        {
            using Stream source = AssetLoader.Open(new Uri(rasterPath));
            using var copy = new MemoryStream();
            source.CopyTo(copy);
            return copy.ToArray();
        }

        if (spec.Kind is not (MarkKind.SvgAsset or MarkKind.Flag) || spec.AssetPath is not { } path)
        {
            return null;
        }

        Bitmap? rendered = SvgMarkRenderer.Render(path, IconSize, tint: null);
        if (rendered is null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        rendered.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }

    public IDictionary<string, string> GetComicFields() =>
        IssueListFieldCatalog.SortFields.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.DisplayName);
}
