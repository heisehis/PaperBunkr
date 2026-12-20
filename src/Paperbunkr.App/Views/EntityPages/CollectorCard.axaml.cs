using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.EntityPages;

public partial class CollectorCard : UserControl
{
    private const double MaxTiltX = 7;
    private const double MaxTiltY = 9;

    private MetadataEntityDetailScreenViewModel? _viewModel;
    private IInputService? _inputService;
    private IDisposable? _flipTimer;
    private bool _flipped;

    public CollectorCard()
    {
        InitializeComponent();
        CardButton.PointerMoved += OnPointerMovedOverCard;
        CardButton.PointerExited += (_, _) => Rest();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) =>
        {
            Hook();
            _inputService = this.FindAncestorOfType<MetadataEntityDetailScreenView>()?.InputService ?? InputServiceLocator.Current;
            _inputService.BindingsChanged += OnBindingsChanged;
            UpdateHint();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            Unhook();
            if (_inputService is not null) _inputService.BindingsChanged -= OnBindingsChanged;
            _inputService = null;
            CancelFlip();
            Rest();
        };
    }

    public bool IsFlipped => _flipped;

    private void Hook()
    {
        Unhook();
        CancelFlip();
        _viewModel = DataContext as MetadataEntityDetailScreenViewModel;
        if (_viewModel is not null)
        {
            _viewModel.FlipRequested += OnFlipRequested;
            _viewModel.PropertyChanged += OnViewModelChanged;
        }

        Show(false);
        ApplyShape();
        UpdateContent();
        UpdateHint();
    }

    private void Unhook()
    {
        if (_viewModel is null) return;
        _viewModel.FlipRequested -= OnFlipRequested;
        _viewModel.PropertyChanged -= OnViewModelChanged;
        _viewModel = null;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(MetadataEntityDetailScreenViewModel.Name) or nameof(MetadataEntityDetailScreenViewModel.KindLabel))
        {
            CancelFlip();
            Show(false);
            ApplyShape();
        }

        if (e.PropertyName is null or "" or nameof(MetadataEntityDetailScreenViewModel.Name) or nameof(MetadataEntityDetailScreenViewModel.CardRows)
            or nameof(MetadataEntityDetailScreenViewModel.KindLabel) or nameof(MetadataEntityDetailScreenViewModel.BioHidden))
            UpdateContent();
    }

    private void ApplyShape()
    {
        Width = _viewModel?.IsWideImage == true ? 160 : _viewModel?.IsSquircleImage == true ? 128 : 122;
        Frame.Width = _viewModel?.IsWideImage == true ? 142 : _viewModel?.IsSquircleImage == true ? 108 : 100;
        Frame.Height = _viewModel?.IsWideImage == true ? 82 : _viewModel?.IsSquircleImage == true ? 108 : 142;
        Classes.Set("wide", _viewModel?.IsWideImage == true);
        Classes.Set("square", _viewModel?.IsSquircleImage == true);
    }

    private void UpdateContent()
    {
        if (_viewModel is not { } model) return;
        PlateName.Text = model.Name.ToUpperInvariant();
        var rows = model.CardRows;
        string title = rows.FirstOrDefault(row => row.Label == "Real name")?.Value ?? model.Name;
        BackTitle.Text = title.ToUpperInvariant();
        ToolTip.SetTip(BackTitle, title);
        var identity = rows.Where(row => row.Label != "Powers");
        if (!model.IsCreator && !model.IsLocation)
            identity = identity.OrderBy(row => row.Label == "Real name" ? 0 : row.Label == "Origin" ? 1 : 2);
        IdentityRows.ItemsSource = identity.Take(model.IsLocation ? 1 : 2).ToArray();
        var powers = rows.FirstOrDefault(row => row.Label == "Powers");
        PowerGroup.IsVisible = powers is not null;
        PowerText.Text = powers is null ? string.Empty : $"{powers.Label} · {powers.Value}";
        ToolTip.SetTip(PowerText, PowerText.Text);
        ToolTip.SetTip(Back, string.Join(Environment.NewLine, rows.Select(row => $"{row.Label} · {row.Value}")));
    }

    private void OnBindingsChanged(object? sender, EventArgs e) => UpdateHint();

    private void UpdateHint()
    {
        var service = _inputService ?? InputServiceLocator.Current;
        string? key = ShortcutHints.Text(service, InputActionIds.CastFlip);
        FlipHint.Text = key is null ? "COLLECTOR CARD · CLICK TO FLIP" : $"COLLECTOR CARD · CLICK / {key} TO FLIP";
        ToolTip.SetTip(CardButton, key is null ? "Click to flip" : $"Click or press {key} to flip");
    }

    private void CancelFlip()
    {
        _flipTimer?.Dispose();
        _flipTimer = null;
        Turner.Classes.Set("edge", false);
    }

    private void OnFlipRequested(object? sender, EventArgs e)
    {
        if (_viewModel?.CanFlip != true) return;
        if (!MotionPolicy.AllowsMotion(MotionRole.Reveal))
        {
            CancelFlip();
            Show(!_flipped);
            return;
        }

        if (_flipTimer is not null) return;
        Turner.Classes.Set("edge", true);
        _flipTimer = DispatcherTimer.RunOnce(() =>
        {
            _flipTimer = null;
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
        if (!MotionPolicy.AllowsMotion(MotionRole.Hover) || CardButton.Bounds.Width <= 0 || CardButton.Bounds.Height <= 0)
        {
            Rest();
            return;
        }
        var point = e.GetPosition(CardButton);
        double x = Math.Clamp(point.X / CardButton.Bounds.Width, 0, 1), y = Math.Clamp(point.Y / CardButton.Bounds.Height, 0, 1);
        Tilt.RenderTransform = new Rotate3DTransform((0.5 - y) * 2 * MaxTiltX, (x - 0.5) * 2 * MaxTiltY, 0, 0, 0, 0, 700);
        if (Sheen.Background is LinearGradientBrush brush)
        {
            brush.StartPoint = new RelativePoint(x - 0.6, y - 0.6, RelativeUnit.Relative);
            brush.EndPoint = new RelativePoint(x + 0.6, y + 0.6, RelativeUnit.Relative);
        }
    }

    private void Rest() => Tilt.RenderTransform = null;
}
