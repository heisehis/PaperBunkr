using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.ReadingLists.Sources;

public sealed class ComicBookReadingOrdersSource : IReadingListSource, Paperbunkr.Data.Metadata.ICbroTimeline
{
    private const string BaseUrl = "https://comicbookreadingorders.com";

    private static readonly string[] EventTimelineUrls =
    {
        BaseUrl + "/dc/event-timeline/",
        BaseUrl + "/marvel/event-timeline/",
    };

    private static readonly HttpClient Http = CreateClient();

    private const string OverlapNotePhrases = @"takes\s+place\s+during|takes\s+place\s+simultaneously\s+with|occurs\s+during\s+the\s+same\s+time\s+as";

    private static readonly Regex OverlapNotePattern = new(
        $@"(?<original>(?:{OverlapNotePhrases})\s+(?<target>.+?)(?:\s+\((?<year>(?:19|20)\d{{2}})\))?[.!?]?(?=\s*(?:{OverlapNotePhrases}|\z)))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromSeconds(5);

    private readonly object _throttleLock = new();
    private DateTime _lastRequestUtc = DateTime.MinValue;

    private List<ArcSearchResult>? _cachedEvents;

    public string SourceKey => "ComicBookReadingOrders";
    public string DisplayName => "Comic Book Reading Orders";
    public bool RequiresCredentials => false;
    public bool HasBrowsableCatalog => true;

    public async Task<IReadOnlyList<ArcSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        _cachedEvents ??= await LoadEventIndexAsync(cancellationToken).ConfigureAwait(false);
        return _cachedEvents
            .Where(e => e.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public async Task<IReadOnlyList<Paperbunkr.Data.Metadata.CbroTimelineEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var entries = new List<Paperbunkr.Data.Metadata.CbroTimelineEntry>();
        foreach (string indexUrl in EventTimelineUrls)
        {
            string html = await GetHtmlAsync(indexUrl, cancellationToken).ConfigureAwait(false);
            entries.AddRange(ParseTimeline(html, indexUrl.Contains("/dc/", StringComparison.Ordinal) ? "dc" : "marvel"));
        }

        return entries;
    }

    public static List<Paperbunkr.Data.Metadata.CbroTimelineEntry> ParseTimeline(string html, string listKey)
    {
        int heading = html.IndexOf("Event Order", StringComparison.OrdinalIgnoreCase);
        string body = heading >= 0 ? html[heading..] : html;

        var entries = new List<Paperbunkr.Data.Metadata.CbroTimelineEntry>();
        foreach (Match paragraph in Regex.Matches(body, @"<p[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
        {
            string inner = paragraph.Groups[1].Value;
            string text = WebUtility.HtmlDecode(Regex.Replace(inner, "<[^>]+>", string.Empty)).Replace(' ', ' ').Trim();
            var match = Regex.Match(text, @"^(?<name>.+?)\s*\((?<year>(?:19|20)\d{2})\)");
            if (!match.Success)
            {
                continue;
            }

            string name = match.Groups["name"].Value.Trim().TrimEnd('-', '–', '—').Trim();
            if (name.Length == 0)
            {
                continue;
            }

            var href = Regex.Match(inner, @"href=""(?<url>https://comicbookreadingorders\.com/[^""]*/events/[^""]+)""", RegexOptions.IgnoreCase);
            var notes = OverlapNotePattern.Matches(text).Cast<Match>()
                .Select(noteMatch =>
                {
                    string target = noteMatch.Groups["target"].Value.Trim().TrimEnd('.', '!', '?', ' ', '\u00a0');
                    return target.Length == 0 ? null : new Paperbunkr.Data.Metadata.CbroTimelineOverlapNote(
                        noteMatch.Groups["original"].Value.Trim(), target,
                        int.TryParse(noteMatch.Groups["year"].Value, out int targetYear) ? targetYear : null);
                })
                .OfType<Paperbunkr.Data.Metadata.CbroTimelineOverlapNote>()
                .ToList();
            entries.Add(new Paperbunkr.Data.Metadata.CbroTimelineEntry(
                listKey, entries.Count + 1, name, int.Parse(match.Groups["year"].Value, System.Globalization.CultureInfo.InvariantCulture),
                href.Success ? WebUtility.HtmlDecode(href.Groups["url"].Value) : null, notes));
        }

        return entries;
    }

    public async Task<IReadOnlyList<ArcIssue>> GetArcIssuesInOrderAsync(string arcId, CancellationToken cancellationToken)
    {
        string html = await GetHtmlAsync(arcId, cancellationToken).ConfigureAwait(false);
        return ParseIssuesFromHtml(html);
    }

    public async Task<ArcEntryList> GetArcEntriesAsync(string arcId, CancellationToken cancellationToken)
    {
        string html = await GetHtmlAsync(arcId, cancellationToken).ConfigureAwait(false);
        return ParseEntriesFromHtml(html);
    }

    public static List<ArcIssue> ParseIssuesFromHtml(string html) => ParseEntriesFromHtml(html).Issues.ToList();

    public static ArcEntryList ParseEntriesFromHtml(string html)
    {
        html = Regex.Replace(html, @"<style[^>]*>.*?</style>", string.Empty, RegexOptions.Singleline);
        html = Regex.Replace(html, @"<script[^>]*>.*?</script>", string.Empty, RegexOptions.Singleline);

        html = Regex.Replace(html, @"<span style=""color:\s*#0000ff;?"">(.*?)</span>", m => "\n" + NoteMarker + StripTags(m.Groups[1].Value) + "\n", RegexOptions.Singleline);
        html = Regex.Replace(html, @"<h[2-6][^>]*>(.*?)</h[2-6]>", m => "\n" + HeadingMarker + StripTags(m.Groups[1].Value) + "\n", RegexOptions.Singleline | RegexOptions.IgnoreCase);

        html = Regex.Replace(html, @"</p>|<br\s*/?>|</h[1-6]>|</strong>|</b>", "\n", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<span style=""color:", "\n<span style=\"color:", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, "<[^>]+>", string.Empty);

        var result = new List<ArcIssue>();
        var unread = new List<(int After, string Text)>();
        string? section = null;
        string? pendingNote = null;
        foreach (string line in html.Split('\n'))
        {
            string text = WebUtility.HtmlDecode(line).Trim();
            if (text.StartsWith(HeadingMarker, StringComparison.Ordinal))
            {
                section = text[HeadingMarker.Length..].Trim();
                continue;
            }

            if (text.StartsWith(NoteMarker, StringComparison.Ordinal))
            {
                pendingNote = text[NoteMarker.Length..].Trim();
                continue;
            }

            var issueMatch = Regex.Match(text, @"^(?<series>.+?)\s+#(?<number>\d+[A-Za-z]?)\b(?<rest>.*)$");
            if (!issueMatch.Success)
            {
                if (text.Length is > 0 and <= 120 && Regex.IsMatch(text, @"\(\d{4}\)\s*$"))
                {
                    unread.Add((result.Count, text));
                }

                continue;
            }

            int year = 0;
            var yearMatch = Regex.Match(issueMatch.Groups["rest"].Value, @"\((\d{4})\)");
            if (yearMatch.Success)
            {
                int.TryParse(yearMatch.Groups[1].Value, out year);
            }

            string? annotation = string.Join(" | ", new[] { section, pendingNote }.Where(part => !string.IsNullOrWhiteSpace(part)));
            pendingNote = null;
            result.Add(new ArcIssue(issueMatch.Groups["series"].Value.Trim(), issueMatch.Groups["number"].Value, year, CoverImageUrl: null,
                Annotation: annotation.Length == 0 ? null : annotation));
        }

        var skipped = unread.Where(u => u.After > 0 && u.After < result.Count).Select(u => u.Text).ToList();
        return new ArcEntryList(result, skipped);
    }

    private const string NoteMarker = "@@NOTE@@";

    private const string HeadingMarker = "@@HEAD@@";

    private static string StripTags(string html) => WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", string.Empty)).Trim();

    public async Task<ArcOverviewInfo?> GetArcOverviewAsync(string arcId, CancellationToken cancellationToken)
    {
        string html = await GetHtmlAsync(arcId, cancellationToken).ConfigureAwait(false);

        var descMatch = Regex.Match(html, @"<p style=""text-align:\s*justify;?"">(.*?)</p>", RegexOptions.Singleline);
        string? description = descMatch.Success
            ? WebUtility.HtmlDecode(Regex.Replace(descMatch.Groups[1].Value, "<[^>]+>", string.Empty)).Trim()
            : null;

        var imageMatch = Regex.Match(html, @"<meta property=""og:image"" content=""([^""]+)""");
        string? imageUrl = imageMatch.Success ? WebUtility.HtmlDecode(imageMatch.Groups[1].Value) : null;

        return new ArcOverviewInfo(description, imageUrl);
    }

    private async Task<List<ArcSearchResult>> LoadEventIndexAsync(CancellationToken cancellationToken)
    {
        var events = new List<ArcSearchResult>();
        foreach (string indexUrl in EventTimelineUrls)
        {
            string publisher = indexUrl.Contains("/dc/") ? "DC" : "Marvel";
            string html = await GetHtmlAsync(indexUrl, cancellationToken).ConfigureAwait(false);

            foreach (Match m in Regex.Matches(html,
                @"<a[^>]+href=""(https://comicbookreadingorders\.com/(?:marvel|dc)/events/[^""]+)""[^>]*>([^<]+)</a>\s*(?:&#8211;)?\s*(?:\((\d{4})\))?"))
            {
                string url = m.Groups[1].Value;
                string name = WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
                if (string.IsNullOrEmpty(name) || events.Any(e => e.Id == url))
                {
                    continue;
                }

                events.Add(new ArcSearchResult(url, name, Deck: null, publisher, IssueCount: 0));
            }
        }

        return events;
    }

    private async Task<string> GetHtmlAsync(string url, CancellationToken cancellationToken)
    {
        await ThrottleAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Http.GetStringAsync(url, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new ReadingListSourceException(DisplayName, $"Comic Book Reading Orders request failed: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ReadingListSourceException(DisplayName, "Comic Book Reading Orders did not respond within 20 seconds.");
        }
    }

    private async Task ThrottleAsync(CancellationToken cancellationToken)
    {
        TimeSpan delay;
        lock (_throttleLock)
        {
            delay = MinRequestInterval - (DateTime.UtcNow - _lastRequestUtc);
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }

        lock (_throttleLock)
        {
            _lastRequestUtc = DateTime.UtcNow;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Paperbunkr/0.1 (comic library manager)");
        return client;
    }
}
