using System;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrComicDisplay : IComicDisplay
{
    private readonly ReaderScreenViewModel _reader;

    public PaperbunkrComicDisplay(ReaderScreenViewModel reader)
    {
        _reader = reader;
        _reader.CurrentPageIndexChanged += OnCurrentPageIndexChanged;
    }

    public Issue? CurrentBook => _reader.LoadedIssue;

    public int CurrentPageIndex => _reader.CurrentPageIndex;

    public int PageCount => _reader.PageCount;

    public event Action<int>? CurrentPageIndexChanged;

    private void OnCurrentPageIndexChanged(int index) => CurrentPageIndexChanged?.Invoke(index);

    public void NextPage() => _reader.GoToPage(_reader.CurrentPageIndex + 1);

    public void PreviousPage() => _reader.GoToPage(_reader.CurrentPageIndex - 1);

    public void GoToPage(int index) => _reader.GoToPage(index);
}
