using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class WelcomeTourOverlay : UserControl
{
    private const double CutoutPadding = 6;

    private Path? _scrimPath;
    private Border? _callout;
    private WelcomeTourOverlayViewModel? _viewModel;

    public WelcomeTourOverlay()
    {
        InitializeComponent();
        _scrimPath = this.FindControl<Path>("ScrimPath");
        _callout = this.FindControl<Border>("Callout");

        DataContextChanged += (_, _) => AttachViewModel();
        SizeChanged += (_, _) => UpdateHighlight();
        AttachedToVisualTree += (_, _) => UpdateHighlight();
    }

    private void AttachViewModel()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as WelcomeTourOverlayViewModel;

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        UpdateHighlight();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WelcomeTourOverlayViewModel.CurrentStepIndex))
        {
            UpdateHighlight();
        }
    }

    private void UpdateHighlight()
    {
        if (_scrimPath is null || _callout is null || _viewModel is null || !IsEffectivelyVisible)
        {
            return;
        }

        var mainWindow = this.FindAncestorOfType<MainWindow>();
        var target = mainWindow?.FindControl<Control>(_viewModel.CurrentStep.TargetElementName);
        if (mainWindow is null || target is null)
        {
            _viewModel.NextCommand.Execute(null);
            return;
        }

        Point? origin = target.TranslatePoint(new Point(0, 0), this);
        if (origin is null)
        {
            _viewModel.NextCommand.Execute(null);
            return;
        }

        var cutout = new Rect(
            origin.Value.X - CutoutPadding,
            origin.Value.Y - CutoutPadding,
            target.Bounds.Width + CutoutPadding * 2,
            target.Bounds.Height + CutoutPadding * 2);

        _scrimPath.Data = new CombinedGeometry
        {
            GeometryCombineMode = GeometryCombineMode.Exclude,
            Geometry1 = new RectangleGeometry(new Rect(Bounds.Size)),
            Geometry2 = new RectangleGeometry(cutout),
        };

        _callout.Measure(Size.Infinity);
        double calloutWidth = Math.Max(_callout.Bounds.Width, _callout.DesiredSize.Width);
        double calloutHeight = Math.Max(_callout.Bounds.Height, _callout.DesiredSize.Height);
        const double gap = 20;
        bool beside = cutout.Right + gap + calloutWidth <= Bounds.Width - 16 && cutout.X < Bounds.Width / 3 && cutout.Y > 56;
        double calloutX = beside ? cutout.Right + gap : Math.Clamp(cutout.Center.X - (calloutWidth / 2), 16, Math.Max(16, Bounds.Width - calloutWidth - 16));
        double calloutY = beside
            ? Math.Clamp(cutout.Center.Y - (calloutHeight / 2), 16, Math.Max(16, Bounds.Height - calloutHeight - 16))
            : cutout.Bottom + gap;
        Canvas.SetLeft(_callout, calloutX);
        Canvas.SetTop(_callout, calloutY);

        Place(Ring, cutout.X, cutout.Y);
        Ring.Width = cutout.Width;
        Ring.Height = cutout.Height;

        double cx = Math.Clamp(cutout.Center.X, calloutX + 16, calloutX + calloutWidth - 16);
        double cy = Math.Clamp(cutout.Center.Y, calloutY + 16, calloutY + calloutHeight - 16);
        Arrow.Data = beside
            ? Geometry.Parse(FormattableString.Invariant($"M{calloutX - 10},{cy} L{calloutX + 1},{cy - 10} L{calloutX + 1},{cy + 10} Z"))
            : Geometry.Parse(FormattableString.Invariant($"M{cx},{calloutY - 10} L{cx - 10},{calloutY + 1} L{cx + 10},{calloutY + 1} Z"));
    }

    private static void Place(Control control, double x, double y)
    {
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
    }
}
