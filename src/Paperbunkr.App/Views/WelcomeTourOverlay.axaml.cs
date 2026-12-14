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

        double calloutWidth = Math.Max(_callout.Bounds.Width, _callout.DesiredSize.Width);
        double calloutHeight = Math.Max(_callout.Bounds.Height, _callout.DesiredSize.Height);
        double calloutX = Math.Min(cutout.Right + 16, Math.Max(0, Bounds.Width - calloutWidth - 16));
        bool below = cutout.Right + 16 + calloutWidth > Bounds.Width && cutout.Bottom + 12 + calloutHeight <= Bounds.Height;
        double calloutY = below
            ? cutout.Bottom + 12
            : Math.Max(0, Math.Min(origin.Value.Y, Bounds.Height - calloutHeight - 16));
        Canvas.SetLeft(_callout, calloutX);
        Canvas.SetTop(_callout, calloutY);
    }
}
