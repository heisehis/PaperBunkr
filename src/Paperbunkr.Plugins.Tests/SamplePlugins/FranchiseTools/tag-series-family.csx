var book = Books.First();
var family = Environment.Metadata.GetSeriesFamily(new Series { Id = book.SeriesId });
var seriesIds = new HashSet<int>(family.Select(s => s.Id)) { book.SeriesId };

var toTag = Environment.App.GetLibraryBooks().Where(i => seriesIds.Contains(i.SeriesId)).ToList();

Environment.App.AskQuestion(
    $"Tag {toTag.Count} issue(s) across {seriesIds.Count} connected series?",
    "Yes",
    "No");

int tagged = 0;
foreach (var issue in toTag)
{
    if (Environment.Writer.AddTag(issue, "franchise"))
    {
        tagged++;
    }
}

return tagged;
