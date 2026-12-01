using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine.Scraping;
using Avalonia.Threading;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed partial class ScrapeBatchHeaderViewModel : ObservableObject
{
    private readonly Action _onCancel;

    [ObservableProperty]
    private int _total;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private int _currentIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressLabel))]
    private ScrapePhase _phase = ScrapePhase.Single;

    [ObservableProperty]
    private string _currentBookLabel = string.Empty;

    [ObservableProperty]
    private Bitmap? _currentCover;

    public string ProgressLabel => Phase switch
    {
        ScrapePhase.AutoMatching => $"Auto-matching {CurrentIndex} of {Total}",
        ScrapePhase.Reviewing => $"Reviewing {CurrentIndex} of {Total}",
        _ => $"Book {CurrentIndex} of {Total}",
    };

    public ScrapeBatchHeaderViewModel(int total, Action onCancel)
    {
        _total = total;
        _onCancel = onCancel;
    }

    public void ReportProgress(ScrapePhase phase, int total, int index, string bookLabel, byte[]? coverBytes)
    {
        void ApplyProgress()
        {
            Phase = phase;
            Total = total;
            CurrentIndex = index;
            CurrentBookLabel = bookLabel;
            CurrentCover = DecodeOrNull(coverBytes);
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            ApplyProgress();
        }
        else
        {
            Dispatcher.UIThread.Post(ApplyProgress);
        }
    }

    private static Bitmap? DecodeOrNull(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    [RelayCommand]
    private void Cancel() => _onCancel();
}
