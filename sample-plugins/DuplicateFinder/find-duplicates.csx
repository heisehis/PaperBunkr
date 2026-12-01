var library = Environment.App.GetLibraryBooks().ToList();
var duplicateGroups = new List<string>();

foreach (var book in Books)
{
    var matches = library
        .Where(other => other.Id != book.Id && other.SeriesId == book.SeriesId && (other.Number ?? string.Empty) == (book.Number ?? string.Empty))
        .ToList();

    if (matches.Count > 0)
    {
        duplicateGroups.Add($"Series #{book.SeriesId} issue {book.Number} ({matches.Count + 1} copies)");
    }
}

if (duplicateGroups.Count > 0)
{
    Environment.App.AskQuestion(
        "Found " + duplicateGroups.Count + " duplicate group(s):\n" + string.Join("\n", duplicateGroups),
        "OK",
        string.Empty);
}

return duplicateGroups;
