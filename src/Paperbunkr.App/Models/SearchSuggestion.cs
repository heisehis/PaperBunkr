namespace Paperbunkr.App.Models;

public enum SearchSuggestionKind
{
    Recent,
    Value,
    SavedSearch,
    FieldHint,
}

public class SearchSuggestion
{
    public required SearchSuggestionKind Kind { get; init; }

    public required string DisplayText { get; init; }

    public string? InsertText { get; init; }

    public int? CollectionId { get; init; }
}
