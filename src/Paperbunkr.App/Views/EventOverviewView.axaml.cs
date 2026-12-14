using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class EventOverviewView : UserControl
{
    private static readonly DataFormat<EventCard> DragFormat = DataFormat.CreateInProcessFormat<EventCard>("paperbunkr-event-issue");
    private const double DragThreshold = 6;

    private EventPageViewModel? _page;
    private Point? _pressPoint;
    private PointerPressedEventArgs? _pressArgs;
    private EventCard? _pressCard;
    private bool _dragging;

    public EventOverviewView()
    {
        InitializeComponent();
        CardsHost.AddHandler(PointerPressedEvent, OnCardsPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        CardsHost.AddHandler(PointerMovedEvent, OnCardsPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        CardsHost.AddHandler(PointerReleasedEvent, (_, _) => ResetPress(), RoutingStrategies.Tunnel, handledEventsToo: true);
        CardsHost.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        CardsHost.AddHandler(DragDrop.DropEvent, OnDrop);
        DataContextChanged += (_, _) =>
        {
            if (_page is not null)
            {
                _page.ScrollToPanelRequested -= OnScrollToPanel;
            }

            _page = DataContext as EventPageViewModel;
            if (_page is not null)
            {
                _page.ScrollToPanelRequested += OnScrollToPanel;
            }
        };
    }

    private void OnScrollToPanel(string panel)
    {
        Control target = string.Equals(panel, "related", StringComparison.Ordinal) ? RelatedPanel : IssuesPanel;
        Dispatcher.UIThread.Post(() => target.BringIntoView(), DispatcherPriority.Background);
    }

    private static EventCard? CardAt(object? source) =>
        source is Visual visual
            ? (visual as StyledElement)?.DataContext as EventCard ?? visual.FindAncestorOfType<Button>(includeSelf: true)?.DataContext as EventCard
            : null;

    private void OnCardsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(CardsHost).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressCard = CardAt(e.Source) is { IsOwned: true } card ? card : null;
        _pressPoint = _pressCard is null ? null : e.GetPosition(CardsHost);
        _pressArgs = _pressCard is null ? null : e;
    }

    private async void OnCardsPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_page is not null)
        {
            _page.HoveredIssueId = CardAt(e.Source)?.IssueId ?? _page.HoveredIssueId;
        }

        if (_dragging || _pressPoint is not Point start || _pressCard is not { } pressedCard || _pressArgs is not { } pressed)
        {
            return;
        }

        var delta = e.GetPosition(CardsHost) - start;
        if (Math.Abs(delta.X) < DragThreshold && Math.Abs(delta.Y) < DragThreshold)
        {
            return;
        }

        _dragging = true;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DragFormat, pressedCard));
            await DragDrop.DoDragDropAsync(pressed, data, DragDropEffects.Move);
        }
        finally
        {
            _dragging = false;
            ResetPress();
        }
    }

    private void ResetPress()
    {
        if (!_dragging)
        {
            _pressPoint = null;
            _pressCard = null;
            _pressArgs = null;
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Formats.Contains(DragFormat) && CardAt(e.Source) is { IsOwned: true } ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (_page is null || e.DataTransfer.TryGetValue(DragFormat) is not { } dragged || CardAt(e.Source) is not { IsOwned: true } target)
        {
            return;
        }

        e.Handled = true;
        _page.MoveCardTo(dragged, target);
    }
}
