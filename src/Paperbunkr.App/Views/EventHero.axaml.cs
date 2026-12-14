using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Controls.EventWeave;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class EventHero : UserControl
{
    private EventPageViewModel? _page;

    public EventHero()
    {
        InitializeComponent();
        Weave.CursorMoved += ShowSlot;
        Weave.Activated += index => OpenAt(index, read: false);
        Weave.Opened += index => OpenAt(index, read: true);
        Weave.SoloChanged += solo =>
        {
            if (_page is not null)
            {
                _page.SoloSeriesId = solo;
            }
        };
        Weave.SizeChanged += (_, _) => Dispatcher.UIThread.Post(() => ShowSlot(Weave.Cursor1), DispatcherPriority.Loaded);
        NameBox.AddHandler(KeyDownEvent, OnNameKeyDown, RoutingStrategies.Tunnel);
        NameBox.LostFocus += (_, _) => _page?.CommitRenameCommand.Execute(null);
        DataContextChanged += (_, _) =>
        {
            if (_page is not null)
            {
                _page.PropertyChanged -= OnPageChanged;
            }

            _page = DataContext as EventPageViewModel;
            if (_page is not null)
            {
                _page.PropertyChanged += OnPageChanged;
            }

            ShowSlot(Weave.Cursor1);
        };
    }

    public WeaveControl WeaveControl => Weave;

    private void OnPageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EventPageViewModel.Story))
        {
            Dispatcher.UIThread.Post(() => ShowSlot(Weave.Cursor1), DispatcherPriority.Loaded);
        }
        else if (e.PropertyName == nameof(EventPageViewModel.IsRenaming) && _page is { IsRenaming: true })
        {
            Dispatcher.UIThread.Post(() =>
            {
                NameBox.Focus(NavigationMethod.Tab);
                NameBox.SelectAll();
            }, DispatcherPriority.Loaded);
        }
        else if (e.PropertyName == nameof(EventPageViewModel.HoveredIssueId) && _page?.HoveredIssueId is int issueId && _page.Story is { } story)
        {
            for (int i = 0; i < story.Count; i++)
            {
                if (story[i].IssueId == issueId)
                {
                    Weave.MoveCursor(i);
                    break;
                }
            }
        }
    }

    private void ShowSlot(int index)
    {
        if (_page?.Story is not { } story || index < 0 || index >= story.Count)
        {
            SlotImage.Source = null;
            AsyncCoverImage.SetSourceId(SlotImage, null);
            SlotLabel.Text = string.Empty;
            SlotState.Text = string.Empty;
            SlotNumber.Text = string.Empty;
            return;
        }

        var node = story[index];
        if (node.IssueId != _slotIssue)
        {
            _slotIssue = node.IssueId;
            Wipe();
        }

        AsyncCoverImage.SetSourceId(SlotImage, node.CoverKey);
        SlotImage.Opacity = node.IsGhost ? 0.4 : 1;
        SlotNumber.Text = (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
        SlotLabel.Text = node.Label;
        SlotState.Text = (index == _page.NextUpIndex ? "Up next"
            : node.IsGhost ? (node.IsOwnedElsewhere ? "Not in this event" : "Not in your library")
            : node.IsRead ? "Read"
            : node.Role.ToString()).ToUpperInvariant();

        if (index < Weave.Points.Count && Weave.TranslatePoint(new Point(Weave.Points[index].X, Weave.Points[index].Y), Rays) is { } origin)
        {
            Rays.Origin = origin;
        }
    }

    private int _slotIssue;
    private DispatcherTimer? _wipe;

    private void Wipe()
    {
        _wipe?.Stop();
        if (!MotionPolicy.AllowsMotion(MotionRole.Replace))
        {
            SlotImage.Clip = null;
            return;
        }

        var start = System.DateTime.UtcNow;
        var length = MotionTokens.Get(MotionRole.Replace).Move + MotionTokens.Get(MotionRole.Replace).Fade;
        var area = new RectangleGeometry(new Rect(0, 0, 0, SlotArt.Height));
        SlotImage.Clip = area;
        _wipe = new DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(16) };
        _wipe.Tick += (_, _) =>
        {
            double t = length <= System.TimeSpan.Zero ? 1 : (System.DateTime.UtcNow - start) / length;
            if (t >= 1)
            {
                _wipe?.Stop();
                SlotImage.Clip = null;
                return;
            }

            area.Rect = new Rect(0, 0, SlotArt.Width * (1 - System.Math.Pow(1 - t, 3)), SlotArt.Height);
        };
        _wipe.Start();
    }

    private void OpenAt(int index, bool read)
    {
        if (_page?.Story is not { } story || index < 0 || index >= story.Count)
        {
            return;
        }

        if (_page.CardFor(story[index].IssueId) is not { } card)
        {
            _page.Filter = EventMemberFilter.All;
            card = _page.CardFor(story[index].IssueId);
        }

        if (card is null)
        {
            return;
        }

        if (read && card.IsOwned)
        {
            _page.ReadCardCommand.Execute(card);
        }
        else
        {
            _page.ShowCardCommand.Execute(card);
        }
    }

    private void OnSlotClick(object? sender, RoutedEventArgs e) => OpenAt(Weave.Cursor1, read: false);

    private void OnReplayClick(object? sender, RoutedEventArgs e) => Weave.ToggleReplay();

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
