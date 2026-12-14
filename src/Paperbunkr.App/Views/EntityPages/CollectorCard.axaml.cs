using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.EntityPages;

public partial class CollectorCard : UserControl
{
    private const double MaxTiltX = 7;
    private const double MaxTiltY = 9;

    private MetadataEntityDetailScreenViewModel? _viewModel;
    private bool _flipped;

    public CollectorCard()
    {
        InitializeComponent();
        CardButton.PointerMoved += OnPointerMovedOverCard;
        CardButton.PointerExited += (_, _) => Rest();
        DataContextChanged += (_, _) => Hook();
    }

    public bool IsFlipped => _flipped;

    private void Hook()
    {
        if (_viewModel is not null)
        {
            _viewModel.FlipRequested -= OnFlipRequested;
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        _viewModel = DataContext as MetadataEntityDetailScreenViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FlipRequested += OnFlipRequested;
            _viewModel.PropertyChanged += OnViewModelChanged;
        }

        Show(false);
        ApplyShape();
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MetadataEntityDetailScreenViewModel.Name)) Show(false);
        if (e.PropertyName == nameof(MetadataEntityDetailScreenViewModel.KindLabel)) ApplyShape();
    }

    private void ApplyShape()
    {
        Classes.Set("wide", _viewModel?.IsWideImage == true);
        Classes.Set("square", _viewModel?.IsSquircleImage == true);
    }

    private void OnFlipRequested(object? sender, EventArgs e)
    {
        if (_viewModel?.CanFlip != true) return;
        if (!MotionPolicy.AllowsMotion(MotionRole.Reveal))
        {
            Show(!_flipped);
            return;
        }

        Turner.Classes.Set("edge", true);
        DispatcherTimer.RunOnce(() =>
        {
            Show(!_flipped);
            Turner.Classes.Set("edge", false);
        }, MotionTokens.Get(MotionRole.Reveal).Move);
    }

    private void Show(bool flipped)
    {
        _flipped = flipped;
        Front.IsVisible = !flipped;
        Back.IsVisible = flipped;
    }

    private void OnPointerMovedOverCard(object? sender, PointerEventArgs e)
    {
        if (!MotionPolicy.AllowsMotion(MotionRole.Hover) || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var point = e.GetPosition(this);
        double x = Math.Clamp(point.X / Bounds.Width, 0, 1), y = Math.Clamp(point.Y / Bounds.Height, 0, 1);
        Tilt.RenderTransform = new Rotate3DTransform((0.5 - y) * 2 * MaxTiltX, (x - 0.5) * 2 * MaxTiltY, 0, 0, 0, 0, 700);
        if (Sheen.Background is LinearGradientBrush brush)
        {
            brush.StartPoint = new RelativePoint(x - 0.6, y - 0.6, RelativeUnit.Relative);
            brush.EndPoint = new RelativePoint(x + 0.6, y + 0.6, RelativeUnit.Relative);
        }
    }

    private void Rest() => Tilt.RenderTransform = null;
}
