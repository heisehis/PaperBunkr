using Avalonia;
using Avalonia.Controls.Primitives;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Controls;

public class StatusBadge : TemplatedControl
{
    public static readonly StyledProperty<StatusBadgeVariant> VariantProperty =
        AvaloniaProperty.Register<StatusBadge, StatusBadgeVariant>(nameof(Variant));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<StatusBadge, double>(nameof(IconSize), defaultValue: 16d);

    public static readonly DirectProperty<StatusBadge, bool> IsReadProperty =
        AvaloniaProperty.RegisterDirect<StatusBadge, bool>(nameof(IsRead), o => o._isRead);

    public static readonly DirectProperty<StatusBadge, bool> IsInProgressProperty =
        AvaloniaProperty.RegisterDirect<StatusBadge, bool>(nameof(IsInProgress), o => o._isInProgress);

    public static readonly DirectProperty<StatusBadge, bool> IsNewProperty =
        AvaloniaProperty.RegisterDirect<StatusBadge, bool>(nameof(IsNew), o => o._isNew);

    public static readonly DirectProperty<StatusBadge, bool> IsUnreadProperty =
        AvaloniaProperty.RegisterDirect<StatusBadge, bool>(nameof(IsUnread), o => o._isUnread);

    private bool _isUnread;
    private bool _isRead;
    private bool _isInProgress;
    private bool _isNew;

    public StatusBadge()
    {
        Rebuild();
    }

    public StatusBadgeVariant Variant
    {
        get => GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public bool IsRead => _isRead;
    public bool IsInProgress => _isInProgress;
    public bool IsNew => _isNew;
    public bool IsUnread => _isUnread;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == VariantProperty)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        SetAndRaise(IsReadProperty, ref _isRead, Variant == StatusBadgeVariant.Read);
        SetAndRaise(IsInProgressProperty, ref _isInProgress, Variant == StatusBadgeVariant.InProgress);
        SetAndRaise(IsNewProperty, ref _isNew, Variant == StatusBadgeVariant.New);
        SetAndRaise(IsUnreadProperty, ref _isUnread, Variant == StatusBadgeVariant.Unread);
    }
}
