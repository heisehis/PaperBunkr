using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class DetailStage : UserControl
{
    private const double SidePanelMinWidth = 900;

    public static readonly StyledProperty<object?> LeadingContentProperty =
        AvaloniaProperty.Register<DetailStage, object?>(nameof(LeadingContent));

    public DetailStage()
    {
        InitializeComponent();
        SizeChanged += (_, e) => SidePanel.IsVisible = e.NewSize.Width >= SidePanelMinWidth
            && DataContext is IDetailStageSource { Stage.HasProgress: true };
        DataContextChanged += (_, _) => (DataContext as IDetailStageSource)?.Stage.RefreshActions();
    }

    public object? LeadingContent
    {
        get => GetValue(LeadingContentProperty);
        set => SetValue(LeadingContentProperty, value);
    }

    private void OnCoverClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control cover && DataContext is IDetailStageSource { Stage.CoverContext: not null })
        {
            FlyoutBase.ShowAttachedFlyout(cover);
        }
    }
}
