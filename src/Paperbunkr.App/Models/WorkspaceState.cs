using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record LibraryWorkspaceState(
    LibraryContentGranularity Granularity = LibraryContentGranularity.Issue,
    IssueListSortField IssueListSortField = IssueListSortField.Added,
    SortDirection IssueListSortDirection = SortDirection.Descending,
    IssueListGroupField IssueListGroupField = IssueListGroupField.None,
    LibraryViewMode ViewMode = LibraryViewMode.PosterGrid,
    double GridDensity = 1.0,
    bool ShowTileTitles = true,
    bool ShowUnreadBadge = true,
    bool ShowPublisherBadge = true,
    bool ShowLanguageBadge = false,
    bool UseLanguageIcon = false,
    bool ShowContinueReadingButton = false,
    string? SearchQuery = null,
    SearchMode SearchMode = SearchMode.All,
    ContentType? ActiveContentType = null,
    int? ActiveCollectionId = null,
    bool FilterUnreadOnly = false,
    bool FilterMissingIssues = false,
    bool FilterTrackedOnly = false,
    string? DetailsColumns = null,
    LibraryGridCoverFit GridCoverFit = LibraryGridCoverFit.Poster,
    LibraryLens Lens = LibraryLens.All);

public sealed record BooksWorkspaceState(
    BooksSortField SortField = BooksSortField.Title,
    SortDirection SortDirection = SortDirection.Ascending,
    BooksGroupField GroupField = BooksGroupField.None);

public static class WorkspaceStateJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T state) => JsonSerializer.Serialize(state, Options);

    public static LibraryWorkspaceState DeserializeLibrary(string? json) =>
        Deserialize(json, static () => new LibraryWorkspaceState());

    public static BooksWorkspaceState DeserializeBooks(string? json) =>
        Deserialize(json, static () => new BooksWorkspaceState());

    public static ListLayoutState DeserializeListLayout(string? json) =>
        Deserialize(json, static () => new ListLayoutState());

    private static T Deserialize<T>(string? json, Func<T> fallback)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return fallback();
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) is { } value ? value : fallback();
        }
        catch (JsonException)
        {
            return fallback();
        }
    }
}
