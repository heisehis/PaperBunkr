using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class BooksScreenViewModel
{
    [ObservableProperty]
    private BookCardSample? _previewBook;

    [ObservableProperty]
    private bool _isPreviewOpen;

    public double? PreviewRating
    {
        get => PreviewBook?.RatingValue;
        set
        {
            if (PreviewBook is not { } book || PreviewRating == value)
            {
                return;
            }

            if (new BookQuickEditService().SetRating(new[] { book.BookId }, (float?)value))
            {
                LoadFromDatabase();
            }
        }
    }

    partial void OnPreviewBookChanged(BookCardSample? value) => OnPropertyChanged(nameof(PreviewRating));

    [RelayCommand]
    private void ShowBookPreview(BookCardSample? book)
    {
        if (book is null || book.IsGhost)
        {
            return;
        }

        PreviewBook = book;
        IsPreviewOpen = true;
    }

    [RelayCommand]
    private void ToggleBookPreview()
    {
        if (IsPreviewOpen)
        {
            IsPreviewOpen = false;
            return;
        }

        PreviewBook ??= OrderedCards.FirstOrDefault(card => !card.IsGhost);
        IsPreviewOpen = true;
    }

    [RelayCommand]
    private void OpenPreviewBook()
    {
        if (PreviewBook is { } book)
        {
            _goBookDetail(book.BookId);
        }
    }

    [RelayCommand]
    private void EditPreviewBook()
    {
        if (PreviewBook is { } book)
        {
            _goEditBook(book.BookId);
        }
    }

    [RelayCommand]
    private void ReadPreviewBook()
    {
        if (PreviewBook is { } book)
        {
            GoReaderForBook?.Invoke(book.BookId, book.Format);
        }
    }

    [RelayCommand]
    private void ReadBook(BookCardSample? book)
    {
        if (book is { IsGhost: false })
        {
            GoReaderForBook?.Invoke(book.BookId, book.Format);
        }
    }
}
