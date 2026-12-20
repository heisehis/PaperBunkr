using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Covers;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.VirtualTags;

namespace Paperbunkr.App.Models;

public sealed partial class IssueListRow : ObservableObject, ISelectableCard, IVariableWidthTile, ICoverKeyProvider, ITileProgressSource, IPlaceholderCoverSource
{
    double IVariableWidthTile.PreferredWidth => PanoramaCellWidth;

    public int Id { get; init; }
    public int SeriesId { get; init; }
    public required string SeriesName { get; init; }
    public string? Number { get; init; }
    public float? NumberSortKey { get; init; }
    public required string Title { get; init; }
    public string? Writer { get; init; }
    public string? Publisher { get; init; }
    public string? Genre { get; init; }
    public string? Format { get; init; }
    public string? Tags { get; init; }
    public DateTime? AddedTime { get; init; }
    public DateTime? OpenedTime { get; init; }
    public DateTime? ReleasedTime { get; init; }
    public int? Year { get; init; }
    public int? PageCount { get; init; }
    public long? FileSize { get; init; }
    public float? Rating { get; init; }
    public float? CommunityRating { get; init; }
    public double ReadPercentage { get; init; }
    public int OpenCount { get; init; }
    public bool IsMissing { get; init; }
    public required IBrush CoverBrush { get; init; }

    public string? Volume { get; init; }
    public float? VolumeSortKey { get; init; }
    public string? Penciller { get; init; }
    public string? Inker { get; init; }
    public string? Colorist { get; init; }
    public string? Letterer { get; init; }
    public string? CoverArtist { get; init; }
    public string? Editor { get; init; }
    public string? Translator { get; init; }
    public string? Characters { get; init; }
    public string? Teams { get; init; }
    public string? Locations { get; init; }
    public float? BookPrice { get; init; }
    public string? BookAge { get; init; }
    public string? BookStore { get; init; }
    public string? BookOwner { get; init; }
    public string? BookCondition { get; init; }
    public string? BookCollectionStatus { get; init; }
    public string? BookLocation { get; init; }
    public string? ISBN { get; init; }
    public bool IsRead { get; init; }
    public string? Imprint { get; init; }
    public string? LanguageIso { get; init; }
    public string? AgeRating { get; init; }
    public string? StoryArc { get; init; }
    public string? MainCharacterOrTeam { get; init; }
    public string? SeriesGroup { get; init; }
    public string? FilePath { get; init; }
    public string? Summary { get; init; }
    public string? FileName { get; init; }
    public string? FileDirectory { get; init; }
    public DateTime? FileModifiedTime { get; init; }
    public DateTime? FileCreationTime { get; init; }
    public string? FileFormat { get; init; }
    public int? Count { get; init; }
    public string? AlternateSeries { get; init; }
    public string? AlternateNumber { get; init; }
    public int? AlternateCount { get; init; }
    public int? Month { get; init; }
    public int? Day { get; init; }
    public string? ScanInformation { get; init; }
    public int BookmarkCount { get; init; }

    public string? ContentTypeLabel { get; init; }

    public string? SeriesStatusLabel { get; init; }
    public string? ReadingStatusLabel { get; init; }
    public string? ReadingDirectionLabel { get; init; }

    public bool IsMangaFamily => ContentTypeLabel is "Manga" or "Manhua" or "Manhwa";

    public bool IsRemote { get; init; }

    public string? RemoteSourceName { get; init; }

    public bool HasFile => !string.IsNullOrEmpty(FilePath) || IsRemote;

    public string CoverKey => CoverFingerprint.Stem(Id, FilePath, FileSize);
    public bool HasPublisher => !string.IsNullOrWhiteSpace(Publisher);
    public bool HasLanguage => !string.IsNullOrWhiteSpace(LanguageIso);

    public bool HasRating => Rating.HasValue;

    public bool HasCustomCover { get; init; }

    public bool DogEarEligible => DogEarEligibility.IsEligible(PageCount, IsMissing, HasCustomCover) && HasFile;

    private const int SummaryExcerptMaxLength = 150;

    public string? WriterAndPenciller => string.Join(", ", new[] { Writer, Penciller }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public bool HasWriterAndPenciller => !string.IsNullOrEmpty(WriterAndPenciller);

    public string? SummaryExcerpt => string.IsNullOrEmpty(Summary)
        ? null
        : Summary.Length <= SummaryExcerptMaxLength ? Summary : Summary[..SummaryExcerptMaxLength] + "…";

    public bool HasSummaryExcerpt => !string.IsNullOrEmpty(SummaryExcerpt);

    public bool HasSummary => !string.IsNullOrWhiteSpace(Summary);

    public string PreviewSubtitle => string.Join(" · ", new[]
    {
        string.IsNullOrWhiteSpace(Number) ? null : $"#{Number}",
        string.IsNullOrWhiteSpace(Title) || Title == $"#{Number}" || string.Equals(Title, SeriesName, StringComparison.OrdinalIgnoreCase) ? null : Title,
    }.Where(s => s is not null));

    public string PreviewDateAndPages => string.Join(" · ", new[]
    {
        ReleasedTime is { } released ? released.ToString("MMM yyyy", System.Globalization.CultureInfo.CurrentCulture) : Year?.ToString(),
        PageCount is > 0 ? $"{PageCount} pages" : null,
    }.Where(s => !string.IsNullOrEmpty(s)));

    public bool HasAgeRating => !string.IsNullOrWhiteSpace(AgeRating);

    public bool HasCredits => !string.IsNullOrWhiteSpace(Writer) || !string.IsNullOrWhiteSpace(Penciller) || !string.IsNullOrWhiteSpace(Inker)
        || !string.IsNullOrWhiteSpace(Colorist) || !string.IsNullOrWhiteSpace(Letterer) || !string.IsNullOrWhiteSpace(CoverArtist)
        || !string.IsNullOrWhiteSpace(Editor) || !string.IsNullOrWhiteSpace(Translator);

    public bool HasWriter => !string.IsNullOrWhiteSpace(Writer);
    public bool HasPenciller => !string.IsNullOrWhiteSpace(Penciller);
    public bool HasInker => !string.IsNullOrWhiteSpace(Inker);
    public bool HasColorist => !string.IsNullOrWhiteSpace(Colorist);
    public bool HasLetterer => !string.IsNullOrWhiteSpace(Letterer);
    public bool HasCoverArtist => !string.IsNullOrWhiteSpace(CoverArtist);
    public bool HasEditor => !string.IsNullOrWhiteSpace(Editor);
    public bool HasTranslator => !string.IsNullOrWhiteSpace(Translator);

    public bool HasStoryArc => !string.IsNullOrWhiteSpace(StoryArc);
    public bool HasCharacters => !string.IsNullOrWhiteSpace(Characters);
    public bool HasTeams => !string.IsNullOrWhiteSpace(Teams);
    public bool HasLocations => !string.IsNullOrWhiteSpace(Locations);
    public bool HasGenre => !string.IsNullOrWhiteSpace(Genre);

    public bool HasStory => HasStoryArc || HasCharacters || HasTeams || HasLocations || HasGenre;

    public string? StoryHint => HasStoryArc ? StoryArc : HasCharacters ? Characters : Genre;

    public string? PreviewFormat => !string.IsNullOrWhiteSpace(FileFormat) ? FileFormat : Format;

    public bool HasFileSection => HasFileSizeDisplay || !string.IsNullOrWhiteSpace(PreviewFormat) || !string.IsNullOrWhiteSpace(FileName);

    public string FileHint => string.Join(" · ", new[] { PreviewFormat, FileSizeDisplay, FileName }.Where(s => !string.IsNullOrWhiteSpace(s)));

    public bool HasFileName => !string.IsNullOrWhiteSpace(FileName);

    public bool HasPageCount => PageCount is > 0;

    public string? PageCountDisplay => PageCount?.ToString();

    public bool HasReleaseDate => ReleasedTime is not null || Year is not null;

    public string? ReleaseDisplay => ReleasedTime is { } released ? released.ToString("d MMM yyyy", System.Globalization.CultureInfo.CurrentCulture) : Year?.ToString();

    public string? FileSizeDisplay => IssueListFieldCatalog.FormatFileSize(FileSize);

    public bool HasFileSizeDisplay => !string.IsNullOrEmpty(FileSizeDisplay);

    public bool HasFormat => !string.IsNullOrWhiteSpace(Format);

    public string? EditionRibbonLabel => Format?.Trim().ToLowerInvariant() switch
    {
        "annual" => "ANNUAL",
        "special" or "one shot" or "oneshot" => "SPECIAL",
        "omnibus" => "OMNIBUS",
        "trade paperback" or "tpb" => "TPB",
        "hardcover" or "hc" => "HC",
        "deluxe" => "DELUXE",
        "absolute" => "ABSOLUTE",
        _ => null,
    };

    public bool HasEditionRibbon => EditionRibbonLabel is not null;

    public double PanoramaWidth { get; init; }

    public double PanoramaCellWidth => PanoramaWidth + (2 * SeriesCardSample.PanoramaRingGutter);

    public double HeroCoverHeight => PanoramaWidth > 0 ? SeriesCardSample.HeroCoverWidth * SeriesCardSample.PanoramaHeight / PanoramaWidth : SeriesCardSample.HeroCoverWidth * 1.5;

    public int SeriesIssueCount { get; init; }
    public int SeriesUnreadCount { get; init; }

    public string? CoverTitle => SeriesName;
    public bool IsCoverFileMissing => IsMissing;
    public double ReadFraction => IsRead ? 1.0 : Math.Clamp(ReadPercentage / 100.0, 0.0, 1.0);
    public bool IsFinished => IsRead;
    public bool IsRightToLeft => ReadingDirectionLabel == "RightToLeft";

    public bool? IsFinalIssue { get; init; }
    public bool HasPendingProposal { get; init; }
    public int PendingProposalCount { get; init; }

    public IReadOnlyDictionary<int, string> VirtualTagValues { get; init; } = new Dictionary<int, string>();

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isPreviewed;

    public static IssueListRow FromIssue(Issue issue, Series series, Func<int, bool>? isSelected = null,
        IReadOnlyList<VirtualTagDefinition>? virtualTags = null) => new()
    {
        Id = issue.Id,
        SeriesId = issue.SeriesId,
        SeriesName = series.Name,
        Number = issue.EffectiveNumber(),
        NumberSortKey = issue.NumberSortKey(),
        Title = issue.EffectiveTitle() ?? $"#{issue.EffectiveNumber()}",
        Writer = issue.Writer,
        Publisher = issue.Publisher,
        Genre = issue.JoinedGenre(),
        Format = issue.EffectiveFormat(),
        Tags = issue.JoinedTags(),
        AddedTime = issue.AddedTime,
        OpenedTime = issue.OpenedTime,
        ReleasedTime = issue.ReleasedTime,
        Year = issue.EffectiveYear(),
        PageCount = issue.PageCount,
        FileSize = issue.FileSize,
        Rating = issue.Rating,
        CommunityRating = issue.CommunityRating,
        ReadPercentage = issue.ReadPercentage(),
        OpenCount = issue.OpenCount,
        IsMissing = issue.FileIsMissing,
        IsRemote = issue.RemoteSourceId is not null,
        RemoteSourceName = issue.RemoteSource?.DisplayName ?? series.RemoteSource?.DisplayName,
        HasCustomCover = CustomCoverPaths.Exists(issue.Id),
        CoverBrush = SeriesCardSample.CoverBrushFor(series.Name),
        Volume = issue.EffectiveVolume(),
        VolumeSortKey = issue.VolumeSortKey(),
        Penciller = issue.Penciller,
        Inker = issue.Inker,
        Colorist = issue.Colorist,
        Letterer = issue.Letterer,
        CoverArtist = issue.CoverArtist,
        Editor = issue.Editor,
        Translator = issue.Translator,
        Characters = issue.MainCharacterOrTeam,
        MainCharacterOrTeam = issue.MainCharacterOrTeam,
        Teams = issue.Teams,
        Locations = issue.Locations,
        BookPrice = issue.BookPrice,
        BookAge = issue.BookAge,
        BookStore = issue.BookStore,
        BookOwner = issue.BookOwner,
        BookCondition = issue.BookCondition,
        BookCollectionStatus = issue.BookCollectionStatus,
        BookLocation = issue.BookLocation,
        ISBN = issue.ISBN,
        IsRead = issue.HasBeenRead(),
        Imprint = issue.Imprint,
        LanguageIso = issue.LanguageISO,
        AgeRating = issue.AgeRating,
        StoryArc = issue.StoryArc,
        SeriesGroup = issue.SeriesGroup,
        FilePath = issue.FilePath,
        Summary = issue.Summary,
        FileName = issue.FileName(),
        FileDirectory = issue.FileDirectory(),
        FileModifiedTime = issue.FileModifiedTime,
        FileCreationTime = issue.FileCreationTime,
        FileFormat = issue.FileFormat(),
        Count = issue.EffectiveCount(),
        AlternateSeries = issue.AlternateSeries,
        AlternateNumber = issue.AlternateNumber,
        AlternateCount = issue.AlternateCount,
        Month = issue.Month,
        Day = issue.Day,
        ScanInformation = issue.ScanInformation,
        BookmarkCount = issue.Bookmarks.Count,
        ContentTypeLabel = series.ContentType.ToString(),
        SeriesStatusLabel = series.Status.ToString(),
        ReadingStatusLabel = series.ReadingStatus.ToString(),
        ReadingDirectionLabel = series.ReadingMode.ToString(),
        PanoramaWidth = SeriesCardSample.ComputePanoramaWidth(
            issue.CoverAspectRatio ?? CoverAspectRatioStore.Get(issue.Id) ?? SeriesCardSample.DefaultCoverAspectRatio),
        SeriesIssueCount = series.Issues.Count,
        SeriesUnreadCount = series.Issues.Count(i => i.LastPageRead is null or 0),
        IsFinalIssue = issue.IsFinalIssue,
        HasPendingProposal = issue.MetadataProposals.Any(p => p.Status == MetadataProposalStatus.Pending),
        PendingProposalCount = issue.MetadataProposals.Count(p => p.Status == MetadataProposalStatus.Pending),
        VirtualTagValues = virtualTags is { Count: > 0 }
            ? virtualTags.ToDictionary(t => t.Id, t => VirtualTagTemplateEvaluator.Evaluate(t.CaptionFormat, issue, series))
            : new Dictionary<int, string>(),
        IsSelected = isSelected?.Invoke(issue.Id) ?? false,
    };
}
