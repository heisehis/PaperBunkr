using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public enum DialogSize
{
    Small,
    Medium,
    Large,
    XLarge,
}

public class DialogCard : ContentControl
{
    public const double WindowMargin = 48;

    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<DialogCard, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty =
        AvaloniaProperty.Register<DialogCard, string?>(nameof(Subtitle));

    public static readonly StyledProperty<DialogSize> SizeProperty =
        AvaloniaProperty.Register<DialogCard, DialogSize>(nameof(Size), DialogSize.Medium);

    public static readonly StyledProperty<object?> FooterProperty =
        AvaloniaProperty.Register<DialogCard, object?>(nameof(Footer));

    public static readonly StyledProperty<object?> FooterStartProperty =
        AvaloniaProperty.Register<DialogCard, object?>(nameof(FooterStart));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<DialogCard, ICommand?>(nameof(CloseCommand));

    public static readonly StyledProperty<bool> IsBodyScrollableProperty =
        AvaloniaProperty.Register<DialogCard, bool>(nameof(IsBodyScrollable), defaultValue: true);

    public static readonly StyledProperty<bool> ShowCloseButtonProperty =
        AvaloniaProperty.Register<DialogCard, bool>(nameof(ShowCloseButton), defaultValue: true);

    public static readonly DirectProperty<DialogCard, bool> HasFooterProperty =
        AvaloniaProperty.RegisterDirect<DialogCard, bool>(nameof(HasFooter), o => o.HasFooter);

    public static readonly DirectProperty<DialogCard, ICommand?> EffectiveCloseCommandProperty =
        AvaloniaProperty.RegisterDirect<DialogCard, ICommand?>(nameof(EffectiveCloseCommand), o => o.EffectiveCloseCommand);

    private IDisposable? _sizeSubscription;
    private OverlayShell? _shell;
    private bool _hasFooter;
    private bool _shellShowedClose;
    private ICommand? _effectiveCloseCommand;

    static DialogCard()
    {
        SizeProperty.Changed.AddClassHandler<DialogCard>((card, _) => card.ApplySize());
        FooterProperty.Changed.AddClassHandler<DialogCard>((card, _) => card.UpdateFooter());
        FooterStartProperty.Changed.AddClassHandler<DialogCard>((card, _) => card.UpdateFooter());
        CloseCommandProperty.Changed.AddClassHandler<DialogCard>((card, _) => card.UpdateCloseCommand());
        ShowCloseButtonProperty.Changed.AddClassHandler<DialogCard>((card, _) => card.UpdateCloseCommand());
    }

    public DialogCard() => ApplySize();

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public string? Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }

    public DialogSize Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

    public object? Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }

    public object? FooterStart { get => GetValue(FooterStartProperty); set => SetValue(FooterStartProperty, value); }

    public ICommand? CloseCommand { get => GetValue(CloseCommandProperty); set => SetValue(CloseCommandProperty, value); }

    public bool ShowCloseButton { get => GetValue(ShowCloseButtonProperty); set => SetValue(ShowCloseButtonProperty, value); }

    public bool IsBodyScrollable { get => GetValue(IsBodyScrollableProperty); set => SetValue(IsBodyScrollableProperty, value); }

    public bool HasFooter { get => _hasFooter; private set => SetAndRaise(HasFooterProperty, ref _hasFooter, value); }

    public ICommand? EffectiveCloseCommand { get => _effectiveCloseCommand; private set => SetAndRaise(EffectiveCloseCommandProperty, ref _effectiveCloseCommand, value); }

    public static double WidthFor(DialogSize size) => size switch
    {
        DialogSize.Small => 420,
        DialogSize.Large => 760,
        DialogSize.XLarge => 960,
        _ => 560,
    };

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (TopLevel.GetTopLevel(this) is { } topLevel)
        {
            _sizeSubscription = topLevel.GetObservable(TopLevel.ClientSizeProperty)
                .Subscribe(new SizeObserver(size => MaxHeight = Math.Max(160, size.Height - WindowMargin)));
        }

        _shell = this.FindAncestorOfType<OverlayShell>();
        if (_shell is not null)
        {
            _shellShowedClose = _shell.ShowCloseButton;
            _shell.SetCurrentValue(OverlayShell.ShowCloseButtonProperty, false);
        }

        LetRingShow();

        UpdateCloseCommand();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _sizeSubscription?.Dispose();
        _sizeSubscription = null;
        _shell?.SetCurrentValue(OverlayShell.ShowCloseButtonProperty, _shellShowedClose);
        _shell = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(WidthFor(Size), availableSize.Width);
        Size desired = base.MeasureOverride(availableSize.WithWidth(width));
        return new Size(width, desired.Height);
    }

    private void LetRingShow()
    {
        SetCurrentValue(ClipToBoundsProperty, false);
        if (_shell is null)
        {
            return;
        }

        foreach (var ancestor in this.GetVisualAncestors())
        {
            if (ReferenceEquals(ancestor, _shell))
            {
                break;
            }

            ancestor.SetCurrentValue(ClipToBoundsProperty, false);
        }
    }

    private void ApplySize() => InvalidateMeasure();

    private void UpdateFooter() => HasFooter = Footer is not null || FooterStart is not null;

    private void UpdateCloseCommand() => EffectiveCloseCommand = ShowCloseButton ? CloseCommand ?? _shell?.CloseCommand : null;

    private sealed class SizeObserver(Action<Size> onNext) : IObserver<Size>
    {
        public void OnCompleted() { }

        public void OnError(Exception error) { }

        public void OnNext(Size value) => onNext(value);
    }
}

public static class DialogCardConverters
{
    public static readonly Avalonia.Data.Converters.IValueConverter ScrollBar =
        new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Controls.Primitives.ScrollBarVisibility>(
            scrollable => scrollable ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
}
