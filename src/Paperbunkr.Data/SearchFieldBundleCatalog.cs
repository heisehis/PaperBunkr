using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data;

public static class SearchFieldBundleCatalog
{
    public static readonly IReadOnlyDictionary<SearchMode, Func<Issue, IEnumerable<string?>>> IssueFieldSelectors =
        new Dictionary<SearchMode, Func<Issue, IEnumerable<string?>>>
        {
            [SearchMode.All] = i => new[]
            {
                i.AlternateSeries, i.EffectiveTitle(), i.SeriesGroup, i.StoryArc,
                i.Writer, i.Penciller, i.Inker, i.Colorist, i.Letterer, i.Editor,
                i.Translator, i.CoverArtist, i.Summary, i.Notes, i.Review,
                i.FilePath, i.JoinedGenre(), i.Publisher, i.Imprint, i.Volume,
                i.Number, i.AlternateNumber, i.Format, i.AgeRating, i.JoinedTags(),
                i.MainCharacterOrTeam, i.Teams, i.Locations, i.BookAge, i.BookCollectionStatus,
                i.BookNotes, i.BookOwner, i.BookStore, i.BookLocation, i.ISBN, i.ScanInformation,
            },

            [SearchMode.Series] = i => new[]
            {
                i.AlternateSeries, i.Format, i.SeriesGroup, i.StoryArc,
            },

            [SearchMode.Writer] = i => new[]
            {
                i.Writer,
            },

            [SearchMode.Artists] = i => new[]
            {
                i.Writer, i.Penciller, i.Inker, i.Colorist, i.Editor, i.Translator, i.Letterer, i.CoverArtist,
            },

            [SearchMode.Descriptive] = i => new[]
            {
                i.Notes, i.Summary, i.Review, i.JoinedTags(), i.MainCharacterOrTeam, i.Teams, i.Locations, i.ScanInformation,
            },

            [SearchMode.File] = i => new[]
            {
                i.FilePath,
            },

            [SearchMode.Catalog] = i => new[]
            {
                i.BookAge, i.BookCollectionStatus, i.BookNotes, i.BookOwner, i.BookStore, i.BookLocation, i.ISBN,
            },
        };

    public static Func<Issue, IEnumerable<string?>> For(SearchMode? mode) =>
        mode is { } m && IssueFieldSelectors.TryGetValue(m, out var selector) ? selector : IssueFieldSelectors[SearchMode.All];
}
