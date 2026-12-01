using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine.Scraping;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed partial class SeriesScraperPanelViewModel : ObservableObject
{
    private readonly Func<Task<string>> _runScrape;

    public string SeriesName { get; }

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    public SeriesScraperPanelViewModel(string seriesName, Func<Task<string>> runScrape)
    {
        SeriesName = seriesName;
        _runScrape = runScrape;
    }

    [RelayCommand]
    private async Task Scrape()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = null;
        try
        {
            StatusMessage = await _runScrape().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
