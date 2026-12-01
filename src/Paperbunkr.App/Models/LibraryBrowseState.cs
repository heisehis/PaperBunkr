using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record LibraryBrowseState(ContentType? ActiveContentType, int? ActiveCollectionId, string SearchQuery);
