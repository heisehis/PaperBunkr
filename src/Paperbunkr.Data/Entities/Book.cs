namespace Paperbunkr.Data.Entities;

public class Book
{
    public int Id { get; set; }

    public int? BookSeriesId { get; set; }

    public BookSeries? BookSeries { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Author { get; set; }

    public BookFormat Format { get; set; }

    public string FilePath { get; set; } = string.Empty;

    public string? CoverImagePath { get; set; }

    public string? Summary { get; set; }

    public DateTime? PublishedDate { get; set; }

    public DateTime AddedTime { get; set; }

    public DateTime? LastOpenedTime { get; set; }

    public int LastChapterIndex { get; set; }

    public string? LastBlockId { get; set; }

    public double? LastProgressionFraction { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(200)]
    public string? LastExcerpt { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool Finished
    {
        get => Status == BookReadingStatus.Finished;
        set
        {
            if (value)
            {
                Status = BookReadingStatus.Finished;
            }
            else if (Status == BookReadingStatus.Finished)
            {
                Status = BookReadingStatus.Reading;
            }
        }
    }

    public BookReadingStatus Status { get; set; } = BookReadingStatus.Unread;

    public string? Subtitle { get; set; }

    public string? Publisher { get; set; }

    public string? LanguageISO { get; set; }

    public string? ISBN { get; set; }

    public float? SeriesIndex { get; set; }

    public float? Rating { get; set; }

    public float? CommunityRating { get; set; }

    public int? CommunityRatingCount { get; set; }

    public bool SkipMetadataMatch { get; set; }

    public List<BookTag> Tags { get; set; } = new();

    public List<BookFieldSource> FieldSources { get; set; } = new();

    public int ChapterCount { get; set; }

    public int? CharacterCount { get; set; }

    public List<BookBookmark> Bookmarks { get; set; } = new();

    public double? FontSizeOverride { get; set; }

    public BookFontFamilyOption? FontFamilyOverride { get; set; }

    public BookLineSpacingOption? LineSpacingOverride { get; set; }

    public double? CharacterSpacingOverride { get; set; }

    public double? WordSpacingOverride { get; set; }

    public double? ParagraphSpacingOverride { get; set; }

    public double? PageMarginOverride { get; set; }

    public int? CalibreBookId { get; set; }

    public string? CalibreLibraryId { get; set; }

    public bool? JustifyOverride { get; set; }

    public bool? HyphenateOverride { get; set; }

    public BookTheme? ThemeOverride { get; set; }

    public List<BookHighlight> Highlights { get; set; } = new();

    public List<BookAnnotationImage> AnnotationImages { get; set; } = new();

    public List<CollectionItem> CollectionItems { get; set; } = new();
}
