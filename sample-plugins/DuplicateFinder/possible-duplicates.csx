var library = Environment.App.GetLibraryBooks().ToList();
var groups = library
    .GroupBy(b => (b.SeriesId, Number: b.Number ?? string.Empty))
    .Where(g => g.Count() > 1)
    .Select(g =>
    {
        var books = g.ToList();
        var preferred = books.FirstOrDefault(b => !string.IsNullOrEmpty(b.FilePath) && !b.IsPlaceholder) ?? books[0];
        return new PluginBookGroup($"Series #{g.Key.SeriesId} issue {g.Key.Number}", books, preferred.Id);
    })
    .ToList();

return groups;
