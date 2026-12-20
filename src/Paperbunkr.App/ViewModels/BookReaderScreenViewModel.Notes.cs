using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel
{
    public string SelectedText => _selectedText;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotesAll), nameof(IsNotesHighlights), nameof(IsNotesBookmarks), nameof(ShowNoteHighlights), nameof(ShowNoteBookmarks))]
    private BookNoteKindFilter _notesFilter = BookNoteKindFilter.All;

    public bool IsNotesOpen
    {
        get => IsHighlightsOpen || IsBookmarksOpen;
        set
        {
            if (!value)
            {
                IsHighlightsOpen = false;
                IsBookmarksOpen = false;
            }
        }
    }

    public bool IsNotesAll => NotesFilter == BookNoteKindFilter.All;

    public bool IsNotesHighlights => NotesFilter == BookNoteKindFilter.Highlights;

    public bool IsNotesBookmarks => NotesFilter == BookNoteKindFilter.Bookmarks;

    public bool ShowNoteHighlights => NotesFilter is BookNoteKindFilter.All or BookNoteKindFilter.Highlights;

    public bool ShowNoteBookmarks => NotesFilter is BookNoteKindFilter.All or BookNoteKindFilter.Bookmarks;

    partial void OnIsHighlightsOpenChanged(bool value) => OnPropertyChanged(nameof(IsNotesOpen));

    partial void OnIsBookmarksOpenChanged(bool value)
    {
        if (value)
        {
            NotesFilter = BookNoteKindFilter.Bookmarks;
        }

        OnPropertyChanged(nameof(IsNotesOpen));
    }

    [RelayCommand]
    private void OpenNotes()
    {
        NotesFilter = BookNoteKindFilter.All;
        OpenHighlightsCommand.Execute(null);
    }

    [RelayCommand]
    private void SetNotesFilter(BookNoteKindFilter filter) => NotesFilter = filter;
}
