using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public partial class DetailHero : UserControl
{
    public static readonly StyledProperty<bool> MutedBackdropProperty =
        AvaloniaProperty.Register<DetailHero, bool>(nameof(MutedBackdrop));

    public static readonly StyledProperty<double> HeroHeightProperty =
        AvaloniaProperty.Register<DetailHero, double>(nameof(HeroHeight), 360d);

    public bool MutedBackdrop
    {
        get => GetValue(MutedBackdropProperty);
        set => SetValue(MutedBackdropProperty, value);
    }

    public double HeroHeight
    {
        get => GetValue(HeroHeightProperty);
        set => SetValue(HeroHeightProperty, value);
    }

    public DetailHero()
    {
        InitializeComponent();
    }

    private void ApplyBackdropSetting()
        => Backdrop.Opacity = MutedBackdrop || CosmeticThumbnailSettings.HeroBackdrop ? 1 : 0;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CosmeticThumbnailSettings.OverlaySettingsChanged += ApplyBackdropSetting;
        ApplyBackdropSetting();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CosmeticThumbnailSettings.OverlaySettingsChanged -= ApplyBackdropSetting;
        base.OnDetachedFromVisualTree(e);
    }
}
