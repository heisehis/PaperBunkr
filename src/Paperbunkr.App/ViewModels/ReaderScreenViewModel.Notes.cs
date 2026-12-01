using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public enum NoteItemKind
{
    Note,
    Clip,
    BookmarkNote,
}

public sealed class NoteListItem
{
    public NoteItemKind Kind { get; init; }

    public int PageIndex { get; init; }

    public string PageLabel => $"Page {PageIndex + 1}";

    public string? Text { get; set; }

    public int ClipId { get; init; }

    public string? ImagePath { get; init; }

    public Bitmap? Thumbnail { get; init; }

    public bool IsClip => Kind == NoteItemKind.Clip;

    public bool IsBookmarkNote => Kind == NoteItemKind.BookmarkNote;

    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public string KindLabel => Kind switch
    {
        NoteItemKind.Clip => "Clip",
        NoteItemKind.BookmarkNote => "Bookmark note",
        _ => "Note",
    };
}

public partial class ReaderScreenViewModel
{
    private readonly Dictionary<int, PageNote> _pageNotes = new();
    private readonly HashSet<int> _notedPages = new();
    private List<(int Page, string Note)> _bookmarkNotes = new();

    public ObservableCollection<NoteListItem> NoteItems { get; } = new();

    [ObservableProperty]
    private string _noteDraft = string.Empty;

    [ObservableProperty]
    private bool _hasCurrentNote;

    [ObservableProperty]
    private bool _isNotesSectionExpanded;

    public bool HasNoteItems => NoteItems.Count > 0;

    public event Action? NoteFocusRequested;

    private void HookNotes() => CurrentPageIndexChanged += _ => RefreshNoteDraft();

    private void LoadNotes(PaperbunkrDbContext context, int issueId)
    {
        _pageNotes.Clear();
        _notedPages.Clear();
        foreach (var note in context.PageNotes.Where(n => n.IssueId == issueId))
        {
            _pageNotes[note.PageNumber] = note;
            _notedPages.Add(note.PageNumber);
        }

        _bookmarkNotes = context.IssueBookmarks
            .Where(b => b.IssueId == issueId && b.Note != null && b.Note != string.Empty)
            .OrderBy(b => b.PageNumber)
            .AsEnumerable()
            .Select(b => (b.PageNumber, b.Note!))
            .ToList();
        LoadClips(context, issueId);
        RefreshNoteDraft();
        RebuildNoteItems();
    }

    private void RefreshNoteDraft()
    {
        _pageNotes.TryGetValue(_currentPageIndex, out var note);
        NoteDraft = note?.Text ?? string.Empty;
        HasCurrentNote = note is not null;
    }

    private void RebuildNoteItems()
    {
        NoteItems.Clear();
        var rows = new List<NoteListItem>();
        foreach (var note in _pageNotes.Values)
        {
            rows.Add(new NoteListItem { Kind = NoteItemKind.Note, PageIndex = note.PageNumber, Text = note.Text });
        }

        foreach (var (page, note) in _bookmarkNotes)
        {
            rows.Add(new NoteListItem { Kind = NoteItemKind.BookmarkNote, PageIndex = page, Text = note });
        }

        AddClipRows(rows);
        foreach (var row in rows.OrderBy(r => r.PageIndex).ThenBy(r => r.Kind))
        {
            NoteItems.Add(row);
        }

        OnPropertyChanged(nameof(HasNoteItems));
    }

    [RelayCommand]
    private void SaveNote()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        string text = (NoteDraft ?? string.Empty).Trim();
        if (text.Length > PageNote.MaxTextLength)
        {
            text = text[..PageNote.MaxTextLength];
        }

        if (text.Length == 0)
        {
            DeleteNote();
            return;
        }

        int page = _currentPageIndex;
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var row = context.PageNotes.FirstOrDefault(n => n.IssueId == issueId && n.PageNumber == page);
            if (row is null)
            {
                row = new PageNote { IssueId = issueId, PageNumber = page, CreatedTime = DateTime.UtcNow };
                context.PageNotes.Add(row);
            }

            row.Text = text;
            row.ModifiedTime = DateTime.UtcNow;
            context.SaveChanges();
            _pageNotes[page] = row;
        }

        SetNoteMarker(page, true);
        NoteDraft = text;
        HasCurrentNote = true;
        RebuildNoteItems();
        ToastRequested?.Invoke(new ToastRequest("Note saved", $"Page {page + 1}"));
    }

    [RelayCommand]
    private void DeleteNote()
    {
        if (_loadedIssueId is not int issueId)
        {
            return;
        }

        int page = _currentPageIndex;
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var row = context.PageNotes.FirstOrDefault(n => n.IssueId == issueId && n.PageNumber == page);
            if (row is not null)
            {
                context.PageNotes.Remove(row);
                context.SaveChanges();
            }
        }

        _pageNotes.Remove(page);
        SetNoteMarker(page, false);
        NoteDraft = string.Empty;
        HasCurrentNote = false;
        RebuildNoteItems();
    }

    [RelayCommand]
    private void GoToNoteItem(NoteListItem? item)
    {
        if (item is not null)
        {
            GoToPage(item.PageIndex);
        }
    }

    [RelayCommand]
    private void NoteOnThisPage()
    {
        IsDrawerOpen = true;
        IsNotesSectionExpanded = true;
        NoteFocusRequested?.Invoke();
    }

    [RelayCommand]
    private void ToggleNotesSection()
    {
        IsNotesSectionExpanded = !IsNotesSectionExpanded;
        if (IsNotesSectionExpanded)
        {
            RebuildNoteItems();
        }
    }

    private void SetNoteMarker(int page, bool hasNote)
    {
        if (hasNote)
        {
            _notedPages.Add(page);
        }
        else
        {
            _notedPages.Remove(page);
        }

        if (page < 0 || page >= Thumbnails.Count)
        {
            return;
        }

        var existing = Thumbnails[page];
        Thumbnails[page] = new ReaderThumbnailSample
        {
            CoverBrush = CoverBrush, PageNumber = page + 1, CoverImage = existing.CoverImage, IsSelected = existing.IsSelected, IsBookmarked = existing.IsBookmarked,
            PageType = existing.PageType, IsRotated = existing.IsRotated, SpreadHint = existing.SpreadHint, HasNote = hasNote,
        };
    }
}
