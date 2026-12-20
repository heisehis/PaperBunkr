namespace Paperbunkr.Data.Entities;

public class Issue
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series? Series { get; set; }

    public string? Title { get; set; }

    public string? Number { get; set; }

    public int? Count { get; set; }

    public string? Volume { get; set; }

    public ComicProvider? MetadataSource { get; set; }

    public bool ScrapePermanentlySkipped { get; set; }

    public string? AlternateSeries { get; set; }

    public string? AlternateNumber { get; set; }

    public int? AlternateCount { get; set; }

    public string? StoryArc { get; set; }

    public bool? IsFinalIssue { get; set; }

    public string? StoryArcNumber { get; set; }

    public string? SeriesGroup { get; set; }

    public string? Summary { get; set; }

    public string? Notes { get; set; }

    public string? Review { get; set; }

    public int? Year { get; set; }

    public int? Month { get; set; }

    public int? Day { get; set; }

    public string? Writer { get; set; }

    public string? Penciller { get; set; }

    public string? Inker { get; set; }

    public string? Colorist { get; set; }

    public string? Letterer { get; set; }

    public string? CoverArtist { get; set; }

    public string? Editor { get; set; }

    public string? Translator { get; set; }

    public string? Publisher { get; set; }

    public int? PublisherEntityId { get; set; }

    public Publisher? PublisherEntity { get; set; }

    public string? Imprint { get; set; }

    public string? Upc { get; set; }

    public string? Web { get; set; }

    public int? PageCount { get; set; }

    public int? PreferredCoverPageNumber { get; set; }

    public string? LanguageISO { get; set; }

    public string? Format { get; set; }

    public string? AgeRating { get; set; }

    public string? Characters { get; set; }

    public string? Teams { get; set; }

    public string? Locations { get; set; }

    public List<IssueTag> Tags { get; set; } = new();

    public List<IssueUniverseEvidence> ProviderUniverseEvidence { get; set; } = new();

    public List<IssueProviderStoryArcEvidence> ProviderStoryArcEvidence { get; set; } = new();

    public ReadingMode? ReadingModeOverride { get; set; }

    public ImageFitMode? PageFitModeOverride { get; set; }

    public PageLayoutMode? PageLayoutModeOverride { get; set; }

    public bool? AutoRotateOverride { get; set; }

    public float? BrightnessOverride { get; set; }

    public float? ContrastOverride { get; set; }

    public float? SaturationOverride { get; set; }

    public float? GammaOverride { get; set; }

    public bool? AutoLevelsOverride { get; set; }

    public int? SharpenOverride { get; set; }

    public string? FilePath { get; set; }

    public int? RemoteSourceId { get; set; }

    public RemoteSource? RemoteSource { get; set; }

    public int? RemoteIssueId { get; set; }

    public string? RemoteContentStamp { get; set; }

    public DateTime? AddedTime { get; set; }

    public DateTime? ReleasedTime { get; set; }

    public DateTime? OpenedTime { get; set; }

    public int OpenCount { get; set; }

    public int? LastPageRead { get; set; }

    public bool FileIsMissing { get; set; }

    public string? CustomThumbnailKey { get; set; }

    public double? CoverAspectRatio { get; set; }

    public bool Checked { get; set; }

    public string? MainCharacterOrTeam { get; set; }

    public float? Rating { get; set; }

    public float? CommunityRating { get; set; }

    public int? CommunityRatingCount { get; set; }

    public string? ISBN { get; set; }

    public string? ScanInformation { get; set; }

    public ColorMode ColorMode { get; set; } = ColorMode.Unknown;

    public long? FileSize { get; set; }

    public DateTime? FileModifiedTime { get; set; }

    public DateTime? FileCreationTime { get; set; }

    public int? NewPages { get; set; }

    public string? BookAge { get; set; }

    public string? BookCollectionStatus { get; set; }

    public string? BookCondition { get; set; }

    public string? BookLocation { get; set; }

    public string? BookNotes { get; set; }

    public string? BookOwner { get; set; }

    public float? BookPrice { get; set; }

    public string? BookStore { get; set; }

    public List<IssueCustomValue> CustomValues { get; set; } = new();

    public List<CollectionItem> CollectionItems { get; set; } = new();

    public List<IssueBookmark> Bookmarks { get; set; } = new();

    public List<MetadataProposal> MetadataProposals { get; set; } = new();

    public bool IsPlaceholder { get; set; }

    public int? GcdIssueId { get; set; }

    public bool MissingAcknowledged { get; set; }

    public int MissingVerificationCount { get; set; }

    public bool IsContentEmpty { get; set; }

    public bool EmptyRowAcknowledged { get; set; }

    public bool DuplicateAcknowledged { get; set; }

    public bool EmbeddedDirty { get; set; }

    public string? EmbeddedFingerprint { get; set; }

    public string? EmbeddedFileStamp { get; set; }

    public EmbeddedSyncState EmbeddedSyncState { get; set; } = EmbeddedSyncState.None;

    public string? EmbeddedSyncMessage { get; set; }

    public List<IssueFieldOverride> FieldOverrides { get; set; } = new();
}
