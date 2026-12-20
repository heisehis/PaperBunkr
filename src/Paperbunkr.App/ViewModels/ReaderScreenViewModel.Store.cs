using System.IO;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Store;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    private IReaderStore _store = LibraryReaderStore.Instance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLibraryAction))]
    private string? _libraryActionLabel;

    public bool HasLibraryAction => LibraryActionLabel is not null;

    public ICommand? LibraryActionCommand { get; set; }

    internal int? LoadedIssueId => _loadedIssueId;

    internal int CurrentPageNumber => _currentPageIndex;

    internal void SuspendReading()
    {
        StopAutoScroll();
        FlushPendingPositionSave();
        NextIssueStager?.Discard();
        EndReadingSession();
    }

    private void UseFileTitles(Issue issue)
    {
        BreadcrumbSeries = $"{Path.GetFileName(Path.GetDirectoryName(issue.FilePath))} /";
        if (string.IsNullOrWhiteSpace(issue.Number))
        {
            IssueTitle = Path.GetFileNameWithoutExtension(issue.FilePath) ?? string.Empty;
        }
    }

    private void UseFileEndCard(Issue? current, ReadingOrderStep? step)
    {
        EndCardFinishedLabel = "Finished";
        EndCardNextLabel = step is null ? "That's the last file" : "Next file";
        EndCardNextTitle = step is null ? "No more files in this folder" : Path.GetFileNameWithoutExtension(step.To.FilePath) ?? string.Empty;
        FinishedTitle = Path.GetFileNameWithoutExtension(current?.FilePath) ?? string.Empty;
    }

    internal void ReleaseReading()
    {
        SuspendReading();
        EndComfortVisit();
        ClearPin();
        _clockTimer?.Stop();
        _perfTimer?.Stop();
        _purgeTimer?.Stop();
        _overlayAutoHideTimer?.Stop();
        _decoder?.Dispose();
        _decoder = null;
        CurrentPage = null;
        CurrentPageSecondary = null;
        _loadedIssueId = null;
        _loadedSeriesId = null;
    }

    public IReaderStore Store
    {
        get => _store;
        set
        {
            if (ReferenceEquals(_store, value))
            {
                return;
            }

            if (_loadedIssueId is not null)
            {
                SuspendReading();
                _panelCache.Clear();
                _loadedIssueId = null;
                _loadedSeriesId = null;
            }

            NextIssueStager?.Discard();
            _store = value;
            OnPropertyChanged(nameof(HasAnnotations));
            OnPropertyChanged(nameof(HasProfiles));
            OnPropertyChanged(nameof(HasPageOverrides));
            OnPropertyChanged(nameof(HasPageReports));
            OnPropertyChanged(nameof(HasInfo));
            OnPropertyChanged(nameof(HasLibrary));
        }
    }

    public bool HasAnnotations => Store.Features.HasFlag(ReaderFeatures.Annotations);

    public bool HasProfiles => Store.Features.HasFlag(ReaderFeatures.Profiles);

    public bool HasPageOverrides => Store.Features.HasFlag(ReaderFeatures.PageOverrides);

    public bool HasPageReports => Store.Features.HasFlag(ReaderFeatures.PageReports);

    public bool HasInfo => Store.Features.HasFlag(ReaderFeatures.Info);

    public bool HasLibrary => Store.Features.HasFlag(ReaderFeatures.Library);
}
