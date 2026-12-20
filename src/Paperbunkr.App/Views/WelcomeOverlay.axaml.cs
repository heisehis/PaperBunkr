using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class WelcomeOverlay : UserControl
{
    private WelcomeOverlayViewModel? _viewModel;

    public WelcomeOverlay()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ShowLook();
    }

    private void Attach()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
        }

        _viewModel = DataContext as WelcomeOverlayViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelChanged;
        }

        ShowLook();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WelcomeOverlayViewModel.ActiveLook))
        {
            ShowLook();
        }
    }

    private void ShowLook()
    {
        if (_viewModel is null)
        {
            return;
        }

        var look = _viewModel.ActiveLook;
        Preview.EffectName = look.Effect;
        Preview.Surface = look.SurfaceColor;
        Preview.Ink = look.InkColor;
        Preview.Accent = look.AccentColor;
        Preview.Progress = 1;
        Preview.Status = "Ready when you are";
        Preview.Version = $"Paperbunkr {Services.ReleaseVersion.DisplayString}";

        if (MotionPolicy.AllowsContinuous() && TopLevel.GetTopLevel(this) is not null)
        {
            Preview.Restart();
        }
        else
        {
            Preview.ShowStatic();
        }
    }
}
