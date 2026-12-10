using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.App.Scraper;

public sealed partial class SeriesScraperPanelViewModel : ObservableObject
{
    private readonly Func<Task<string>> _runScrape;
    private readonly Func<SeriesScrapeSummary>? _loadSummary;
    private readonly Func<Task<string>>? _changeMatch;
    private readonly Func<DateTime> _clock;

    public string SeriesName { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScrapeCommand), nameof(ChangeMatchCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLinked), nameof(LinkBadgeText), nameof(SourceText), nameof(DetailText), nameof(HasNewIssues), nameof(NewIssuesText),
        nameof(OtherSourcesText), nameof(HasOtherSources), nameof(HasSummary))]
    private SeriesScrapeSummary? _summary;

    public SeriesScraperPanelViewModel(string seriesName, Func<Task<string>> runScrape, Func<SeriesScrapeSummary>? loadSummary = null,
        Func<Task<string>>? changeMatch = null, Func<DateTime>? clock = null)
    {
        SeriesName = seriesName;
        _runScrape = runScrape;
        _loadSummary = loadSummary;
        _changeMatch = changeMatch;
        _clock = clock ?? (() => DateTime.UtcNow);
        Refresh();
    }

    public bool HasSummary => Summary is not null;

    public bool IsLinked => Summary?.IsLinked == true;

    public string LinkBadgeText => IsLinked ? "Linked" : "Not matched yet";

    public bool CanChangeMatch => _changeMatch is not null;

    public string SourceText
    {
        get
        {
            if (Summary?.Links.FirstOrDefault() is not { } link)
            {
                return "Scrape the series to find its match.";
            }

            string source = ComicProviderFactory.DisplayName(link.Provider);
            if (string.IsNullOrWhiteSpace(link.SourceName))
            {
                return $"{SeriesName} · {source} #{link.ExternalId}";
            }

            return link.SourceYear is int year ? $"{link.SourceName} ({year}) · {source}" : $"{link.SourceName} · {source}";
        }
    }

    public bool HasOtherSources => Summary?.Links.Count > 1;

    public string OtherSourcesText => Summary is { Links.Count: > 1 } s
        ? "Also linked on " + string.Join(", ", s.Links.Skip(1).Select(l => ComicProviderFactory.DisplayName(l.Provider)))
        : string.Empty;

    public string DetailText
    {
        get
        {
            if (Summary is not { } s)
            {
                return string.Empty;
            }

            string matched = s.IssueCount == 1 ? $"{s.MatchedCount} of 1 issue matched" : $"{s.MatchedCount} of {s.IssueCount} issues matched";
            return s.LastScrapedUtc is DateTime last ? $"{matched} · scraped {Ago(last)}" : matched;
        }
    }

    public bool HasNewIssues => Summary?.NewIssuesOut > 0;

    public string NewIssuesText => Summary?.NewIssuesOut == 1 ? "1 new issue out since" : $"{Summary?.NewIssuesOut ?? 0} new issues out since";

    private string Ago(DateTime whenUtc)
    {
        int days = (_clock().Date - whenUtc.Date).Days;
        return days switch
        {
            <= 0 => "today",
            1 => "yesterday",
            _ => $"{days} days ago",
        };
    }

    public void Refresh() => Summary = _loadSummary?.Invoke();

    private bool CanRun() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task Scrape()
    {
        IsBusy = true;
        StatusMessage = null;
        try
        {
            StatusMessage = await _runScrape().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task ChangeMatch()
    {
        if (_changeMatch is null)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = null;
        try
        {
            StatusMessage = await _changeMatch().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }
}
