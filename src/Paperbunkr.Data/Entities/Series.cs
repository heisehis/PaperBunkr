namespace Paperbunkr.Data.Entities;

public class Series
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? SortName { get; set; }

    public ContentType ContentType { get; set; } = ContentType.Unknown;

    public ReadingMode ReadingMode { get; set; } = ReadingMode.LeftToRight;

    public ContentTypeSource ContentTypeSource { get; set; } = ContentTypeSource.Unset;

    public double? ContentTypeConfidence { get; set; }

    public bool ContentTypeLocked { get; set; }

    public ContentType? PreviousContentType { get; set; }

    public ReadingMode? PreviousReadingMode { get; set; }

    public DateTime? ContentTypeAutoAppliedUtc { get; set; }

    public ContentType? ContentTypeSuggestion { get; set; }

    public string? ContentTypeEvidence { get; set; }

    public ContentTypeCheck ContentTypeCheck { get; set; } = ContentTypeCheck.None;

    public DateTime? ContentTypeCheckedUtc { get; set; }

    public PageLayoutMode? PageLayoutMode { get; set; }

    public ImageFitMode? PageFitModeOverride { get; set; }

    public bool? AutoRotateOverride { get; set; }

    public int? ReaderProfileId { get; set; }

    public SeriesStatus Status { get; set; } = SeriesStatus.Unknown;

    public ReadingStatus ReadingStatus { get; set; } = ReadingStatus.Unknown;

    public bool IsComplete => Status == SeriesStatus.Completed;

    public string? Publisher { get; set; }

    public int? PublisherEntityId { get; set; }

    public Publisher? PublisherEntity { get; set; }

    public string? Genre { get; set; }

    public string? Summary { get; set; }

    public float? Rating { get; set; }

    public string? Creator { get; set; }

    public int? RemoteSourceId { get; set; }

    public RemoteSource? RemoteSource { get; set; }

    public int? RemoteSeriesId { get; set; }

    public int? CoverIssueId { get; set; }

    public Issue? CoverIssue { get; set; }

    public string? CustomCoverPath { get; set; }

    public List<SeriesTitle> Titles { get; set; } = new();

    public List<Issue> Issues { get; set; } = new();

    public bool EmptyRowAcknowledged { get; set; }

    public bool TrackerPromptShown { get; set; }

    public List<CollectionItem> CollectionItems { get; set; } = new();

    public int? GcdSeriesId { get; set; }

    public Gcd.GcdMatchSourceKind? GcdMatchSource { get; set; }

    public DateTime? MetronAssociationsCheckedUtc { get; set; }

    public string? Imprint { get; set; }

    public string? AgeRating { get; set; }

    public string? Medium { get; set; }

    public string? Format { get; set; }

    public string? PublicationType { get; set; }

    public bool EmbeddedSyncEnabled { get; set; } = true;

    public string? LockedFields { get; set; }

    public int CanonicalReviewVersion { get; set; }

    public List<SeriesCredit> Credits { get; set; } = new();

    public List<SeriesTag> SeriesTags { get; set; } = new();

    public List<TrackingLink> TrackingLinks { get; set; } = new();

    public List<ContinuityMembership> ContinuityMemberships { get; set; } = new();

    public List<MetadataProposal> MetadataProposals { get; set; } = new();
}
