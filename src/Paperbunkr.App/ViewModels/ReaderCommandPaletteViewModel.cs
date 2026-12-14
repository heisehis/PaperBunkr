using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.ViewModels;

public sealed partial class ReaderPaletteRow : ObservableObject
{
    private readonly Action<ReaderPaletteRow>? _execute;

    public ReaderPaletteRow(ReaderPaletteEntry entry, Action<ReaderPaletteRow>? execute = null, string? groupHeader = null, Bitmap? preview = null)
    {
        Entry = entry;
        GroupHeader = groupHeader;
        Preview = preview;
        _execute = execute;
    }

    [RelayCommand]
    private void Execute() => _execute?.Invoke(this);

    public ReaderPaletteEntry Entry { get; }

    public string? GroupHeader { get; }

    public Bitmap? Preview { get; }

    public string Title => Entry.Title;

    public string Group => Entry.Group;

    public string? Shortcut => Entry.Shortcut;

    public bool HasShortcut => !string.IsNullOrEmpty(Entry.Shortcut);

    [ObservableProperty]
    private bool _isSelected;
}

public sealed partial class ReaderCommandPaletteViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<ReaderPaletteEntry>> _entries;
    private readonly Func<int> _pageCount;
    private readonly Action<int> _goToPage;
    private readonly Action<Action> _post;
    private IReadOnlyList<ReaderPaletteEntry> _snapshot = [];

    public ReaderCommandPaletteViewModel(Func<IReadOnlyList<ReaderPaletteEntry>> entries, Func<int> pageCount, Action<int> goToPage, Action<Action>? post = null)
    {
        _entries = entries;
        _pageCount = pageCount;
        _goToPage = goToPage;
        _post = post ?? (a => Dispatcher.UIThread.Post(a));
    }

    public ObservableCollection<ReaderPaletteRow> Results { get; } = new();

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Placeholder))]
    private bool _isGoToPageMode;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private int _selectedIndex = -1;

    public string Placeholder => IsGoToPageMode
        ? _pageCount() > 0 ? $"Page number (1-{_pageCount()})" : "Page number"
        : "Type a command, or a page number…";

    public bool HasResults => Results.Count > 0;

    public void Open() => Show(goToPage: false);

    public void OpenGoToPage() => Show(goToPage: true);

    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Close()
    {
        IsOpen = false;
    }

    private void Show(bool goToPage)
    {
        _snapshot = goToPage ? [] : _entries();
        IsGoToPageMode = goToPage;
        Query = string.Empty;
        Refresh();
        IsOpen = true;
    }

    partial void OnQueryChanged(string value) => Refresh();

    partial void OnSelectedIndexChanged(int value)
    {
        for (int i = 0; i < Results.Count; i++)
        {
            Results[i].IsSelected = i == value;
        }
    }

    private void Refresh()
    {
        var rows = new List<ReaderPaletteEntry>();

        if (ReaderPaletteCatalog.TryParsePageNumber(Query, out int page) && _pageCount() is int count and > 0)
        {
            int clamped = Math.Clamp(page, 1, count);
            rows.Add(new ReaderPaletteEntry($"Go to page {clamped} of {count}", "Navigate", null, () => _goToPage(clamped - 1)));
        }

        if (!IsGoToPageMode)
        {
            rows.AddRange(ReaderPaletteCatalog.Rank(_snapshot, Query));
        }

        Results.Clear();
        bool grouped = !IsGoToPageMode && string.IsNullOrWhiteSpace(Query);
        string? group = null;
        int previewPage = ReaderPaletteCatalog.TryParsePageNumber(Query, out int typed) && _pageCount() is int total and > 0 ? Math.Clamp(typed, 1, total) - 1 : -1;
        for (int i = 0; i < rows.Count; i++)
        {
            var entry = rows[i];
            string? header = grouped && entry.Group != group ? entry.Group.ToUpperInvariant() : null;
            group = entry.Group;
            var preview = i == 0 && previewPage >= 0 ? PreviewFor?.Invoke(previewPage) : null;
            Results.Add(new ReaderPaletteRow(entry, Execute, header, preview));
        }

        OnPropertyChanged(nameof(HasResults));
        SelectedIndex = Results.Count > 0 ? 0 : -1;
        OnSelectedIndexChanged(SelectedIndex);
    }

    public Func<int, Bitmap?>? PreviewFor { get; set; }

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0)
        {
            return;
        }

        SelectedIndex = (SelectedIndex + delta + Results.Count) % Results.Count;
    }

    [RelayCommand]
    private void ExecuteSelected()
    {
        if (SelectedIndex >= 0 && SelectedIndex < Results.Count)
        {
            Execute(Results[SelectedIndex]);
        }
    }

    internal void Execute(ReaderPaletteRow? row)
    {
        if (row is null)
        {
            return;
        }

        Close();
        var run = row.Entry.Run;
        _post(run);
    }
}
