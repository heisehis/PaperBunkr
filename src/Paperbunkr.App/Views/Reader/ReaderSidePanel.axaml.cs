using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Reader;

public partial class ReaderSidePanel : UserControl
{
    public ReaderSidePanel()
    {
        InitializeComponent();
        CompareHoldButton.AddHandler(PointerPressedEvent, (_, _) => CompareChanged?.Invoke(true), RoutingStrategies.Tunnel);
        CompareHoldButton.AddHandler(PointerReleasedEvent, (_, _) => CompareChanged?.Invoke(false), RoutingStrategies.Tunnel);
        CompareHoldButton.PointerCaptureLost += (_, _) => CompareChanged?.Invoke(false);
        CompareHoldButton.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter)
            {
                CompareChanged?.Invoke(true);
            }
        };
        CompareHoldButton.KeyUp += (_, _) => CompareChanged?.Invoke(false);
        CompareHoldButton.LostFocus += (_, _) => CompareChanged?.Invoke(false);
    }

    public event Action<bool>? CompareChanged;

    internal void FocusNote() => Dispatcher.UIThread.Post(() =>
    {
        NoteBox.Focus();
        NoteBox.CaretIndex = NoteBox.Text?.Length ?? 0;
    });

    private void OnClipCaptionLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: NoteListItem item } box)
        {
            (DataContext as ReaderScreenViewModel)?.CommitClipCaption(item, box.Text);
        }
    }
}
