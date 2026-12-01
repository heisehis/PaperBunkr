using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel
{
    private static readonly TimeSpan JumpBackLifetime = TimeSpan.FromSeconds(6);

    internal static readonly TimeSpan JumpBackSettle = TimeSpan.FromMilliseconds(1500);

    [ObservableProperty]
    private bool _hasJumpBack;

    [ObservableProperty]
    private string? _jumpBackLabel;

    private BookPosition _jumpBackPosition;
    private DateTime _jumpBackSetAt;
    private DispatcherTimer? _jumpBackTimer;

    internal Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

    public Action<ToastRequest>? ShowToast { get; set; }

    public string JumpBackHint =>
        InputServiceLocator.Current.ShortcutText(InputActionIds.BookJumpBack) is { } text ? $"({text})" : string.Empty;

    private void NoteJump(BookPosition from, BookPosition to)
    {
        StopSpeaking();
        if (_source is null || !BookJumpTracker.IsLargeJump(from, to))
        {
            return;
        }

        _jumpBackPosition = from;
        _jumpBackSetAt = Clock();
        JumpBackLabel = from.ChapterIndex >= 0 && from.ChapterIndex < _source.Chapters.Count && from.ChapterIndex != to.ChapterIndex
            ? $"Back to Ch. {from.ChapterIndex + 1}"
            : "Back to where you were";
        HasJumpBack = true;
        OnPropertyChanged(nameof(JumpBackHint));

        if (_jumpBackTimer is null)
        {
            _jumpBackTimer = new DispatcherTimer { Interval = JumpBackLifetime };
            _jumpBackTimer.Tick += OnJumpBackExpired;
        }

        _jumpBackTimer.Stop();
        _jumpBackTimer.Start();
    }

    private void ClearJumpBack()
    {
        _jumpBackTimer?.Stop();
        HasJumpBack = false;
        JumpBackLabel = null;
    }

    private void ClearJumpBackAfterSettle()
    {
        if (HasJumpBack && Clock() - _jumpBackSetAt >= JumpBackSettle)
        {
            ClearJumpBack();
        }
    }

    internal void OnJumpBackExpired(object? sender, EventArgs e) => ClearJumpBack();

    [RelayCommand]
    private void JumpBack()
    {
        if (!HasJumpBack || _source is null)
        {
            return;
        }

        var target = _jumpBackPosition;
        StopSpeaking();
        ClearJumpBack();
        _history.Push(_position);
        _position = target;
        RecomputeCurrentPage();
        PersistPosition();
        PositionRestoreRequested?.Invoke(target.BlockId);
    }

    public bool TryJumpBack()
    {
        if (!HasJumpBack)
        {
            return false;
        }

        JumpBack();
        return true;
    }

    private void ShowSessionSummary(int activeSeconds, int pages)
    {
        if (ShowToast is null || activeSeconds < BookSessionSummary.MinimumActiveSeconds)
        {
            return;
        }

        string? goalLine = null;
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            goalLine = BookSessionSummary.GoalLine(GoalResolver.Build(context, DateTime.UtcNow));
        }
        catch
        {
        }

        if (BookSessionSummary.Format(activeSeconds, pages, goalLine) is { } text)
        {
            ShowToast(new ToastRequest("Reading session", text));
        }
    }
}
