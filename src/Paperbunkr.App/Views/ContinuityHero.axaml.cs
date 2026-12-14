using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ContinuityHero : UserControl
{
    private ContinuityPageViewModel? _page;
    private int _shown;

    public ContinuityHero()
    {
        InitializeComponent();
        River.Hovered += Show;
        River.Opened += id => _page?.OpenRiverEventCommand.Execute(id);
        NameBox.AddHandler(KeyDownEvent, OnNameKeyDown, RoutingStrategies.Tunnel);
        NameBox.LostFocus += (_, _) => _page?.CommitRenameCommand.Execute(null);
        DataContextChanged += (_, _) =>
        {
            if (_page is not null)
            {
                _page.PropertyChanged -= OnPageChanged;
            }

            _page = DataContext as ContinuityPageViewModel;
            if (_page is not null)
            {
                _page.PropertyChanged += OnPageChanged;
            }

            ShowDefault();
        };
    }

    private void OnPageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ContinuityPageViewModel.ShelfItem))
        {
            ShowDefault();
        }
        else if (e.PropertyName == nameof(ContinuityPageViewModel.IsRenaming) && _page is { IsRenaming: true })
        {
            Dispatcher.UIThread.Post(() =>
            {
                NameBox.Focus(NavigationMethod.Tab);
                NameBox.SelectAll();
            }, DispatcherPriority.Loaded);
        }
    }

    private void ShowDefault()
    {
        var events = _page?.ShelfItem?.Events;
        var pick = events?.FirstOrDefault(e => !e.IsFinished) ?? events?.FirstOrDefault();
        if (pick is null)
        {
            _shown = 0;
            var run = _page?.ShelfItem?.Runs.FirstOrDefault(r => r.CoverKey is not null);
            if (run is null)
            {
                AsyncCoverImage.SetSourceId(SlotImage, null);
                SlotImage.Source = null;
            }
            else
            {
                AsyncCoverImage.SetSourceId(SlotImage, run.CoverKey);
            }

            SlotLabel.Text = run?.Name ?? string.Empty;
            SlotState.Text = string.Empty;
            return;
        }

        Show(pick.Id);
    }

    private void Show(int eventId)
    {
        if (_page?.ShelfItem?.Events.FirstOrDefault(e => e.Id == eventId) is not { } item)
        {
            return;
        }

        _shown = item.Id;
        AsyncCoverImage.SetSourceId(SlotImage, item.CoverKey);
        SlotLabel.Text = item.Name;
        SlotState.Text = $"{item.Year} · {item.Read} of {item.Total} read".ToUpperInvariant();
    }

    private void OnSlotClick(object? sender, RoutedEventArgs e)
    {
        if (_shown > 0)
        {
            _page?.OpenRiverEventCommand.Execute(_shown);
        }
    }

    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _page?.CommitRenameCommand.Execute(null);
        }
        else if (e.Key == Key.Escape)
        {
            _page?.CancelRenameCommand.Execute(null);
        }
        else
        {
            return;
        }

        e.Handled = true;
        Dispatcher.UIThread.Post(() => NameButton.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
    }
}
