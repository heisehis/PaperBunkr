using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Paperbunkr.App.Views;

internal sealed class OverlayWindowController
{
    private readonly Control _content;
    private readonly Func<Layoutable?> _getOverlayReference;
    private OverlayHostWindow? _window;
    private UserControl? _host;
    private Layoutable? _trackedReference;

    public OverlayWindowController(Control content, Func<Layoutable?> getOverlayReference)
    {
        _content = content;
        _getOverlayReference = getOverlayReference;
    }

    public bool IsOpen => _window is not null;

    public void SetOpen(bool open)
    {
        if (open)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    private void Show()
    {
        if (_window is not null)
        {
            SyncBounds();
            return;
        }

        var reference = _getOverlayReference();
        if (reference is null || TopLevel.GetTopLevel(reference) is not Window owner)
        {
            return;
        }

        _trackedReference = reference;
        _trackedReference.LayoutUpdated += OnReferenceLayoutUpdated;
        owner.PositionChanged += OnOwnerPositionChanged;

        _host = new UserControl { Content = _content, DataContext = reference.DataContext };
        var window = new OverlayHostWindow { Content = _host };
        _window = window;
        SyncBounds();
        window.Show(owner);
    }

    private void Hide()
    {
        if (_trackedReference is not null)
        {
            _trackedReference.LayoutUpdated -= OnReferenceLayoutUpdated;
            if (TopLevel.GetTopLevel(_trackedReference) is Window owner)
            {
                owner.PositionChanged -= OnOwnerPositionChanged;
            }
            _trackedReference = null;
        }

        if (_window is not null)
        {
            if (_host is not null)
            {
                _host.Content = null;
                _host = null;
            }

            _window.Content = null;
            _window.Close();
            _window = null;
        }
    }

    private void OnOwnerPositionChanged(object? sender, PixelPointEventArgs e) => SyncBounds();

    private void OnReferenceLayoutUpdated(object? sender, EventArgs e) => SyncBounds();

    private void SyncBounds()
    {
        if (_window is null || _trackedReference is null)
        {
            return;
        }

        _window.Position = _trackedReference.PointToScreen(new Point(0, 0));
        _window.Width = Math.Max(1, _trackedReference.Bounds.Width);
        _window.Height = Math.Max(1, _trackedReference.Bounds.Height);
    }
}
