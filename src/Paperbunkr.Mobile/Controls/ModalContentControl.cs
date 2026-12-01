using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.Controls;

/// <summary>
/// Shared behaviour of the modal surfaces (<see cref="BottomSheet"/>, <see cref="ConfirmCard"/>; plan step 1.4):
/// <list type="bullet">
/// <item>Android back closes the top open surface. It goes through the shell's navigation service (the one back handler), never a
/// key handler of its own: while open, the surface registers as the first back target, and the registration is dropped when it
/// closes or leaves the visual tree.</item>
/// <item>Focus moves into the surface on open, cycles inside it (the template sets <c>TabNavigation="Cycle"</c>), and goes back to
/// what had it on close.</item>
/// <item>Closing from a button inside the surface is deferred one dispatcher tick (CLAUDE.md: never detach a control from inside
/// the routed event it is raising).</item>
/// <item><c>:open</c> is set one tick after the surface becomes visible, so its Reveal transition has a start state to run from.</item>
/// </list>
/// </summary>
[PseudoClasses(":open")]
public abstract class ModalContentControl : ContentControl, IBackHandler
{
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<ModalContentControl, bool>(nameof(IsOpen), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<ModalContentControl, string?>(nameof(Title));

    private IInputElement? previousFocus;
    private Button? closeButton;
    private IDisposable? backRegistration;
    private INavigationService? navigationService;
    private bool attached;

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The shell's navigation service. Found from the nearest <see cref="INavigationHost"/> data context when not set
    /// (the shell's <c>MainViewModel</c>), so views don't wire it by hand.</summary>
    public INavigationService? NavigationService
    {
        get => navigationService;
        set
        {
            navigationService = value;
            if (IsOpen && attached)
                RegisterBackHandler();
        }
    }

    /// <summary>Test seam: true while this surface is registered as a back target.</summary>
    internal bool HasBackRegistration => backRegistration is not null;

    /// <summary>Closes after the current input event has finished routing.</summary>
    public void CloseDeferred() => Dispatcher.UIThread.Post(() => SetCurrentValue(IsOpenProperty, false));

    public bool HandleBack()
    {
        if (!IsOpen)
            return false;
        CloseDeferred();
        return true;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (closeButton is not null)
            closeButton.Click -= OnCloseClick;
        base.OnApplyTemplate(e);
        closeButton = e.NameScope.Find<Button>("PART_Close");
        if (closeButton is not null)
            closeButton.Click += OnCloseClick;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        attached = true;
        navigationService ??= this.GetVisualAncestors().OfType<Control>()
            .Select(c => (c.DataContext as INavigationHost)?.Navigation).FirstOrDefault(n => n is not null);
        if (IsOpen)
            Opened();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        attached = false;
        DropBackRegistration();
        PseudoClasses.Set(":open", false);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TitleProperty)
            AutomationProperties.SetName(this, Title);
        if (change.Property != IsOpenProperty || !attached)
            return;
        if (change.GetNewValue<bool>())
            Opened();
        else
            Closed();
    }

    private void Opened()
    {
        RegisterBackHandler();
        previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsOpen || !attached)
                return;
            PseudoClasses.Set(":open", true);
            FocusFirstControl();
        });
    }

    private void Closed()
    {
        DropBackRegistration();
        PseudoClasses.Set(":open", false);
        Dispatcher.UIThread.Post(RestoreFocus);
    }

    private void RegisterBackHandler()
    {
        DropBackRegistration();
        backRegistration = navigationService?.RegisterBackHandler(this);
    }

    private void DropBackRegistration()
    {
        backRegistration?.Dispose();
        backRegistration = null;
    }

    private void FocusFirstControl()
    {
        var first = this.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => control.IsEffectivelyVisible && control.Focusable && control.IsTabStop && control is not ScrollViewer);
        // Unspecified, not Tab: opened by a tap, the surface shouldn't light up a keyboard focus ring (TalkBack has its own).
        first?.Focus(NavigationMethod.Unspecified);
    }

    private void RestoreFocus()
    {
        if (previousFocus is Control control && control.IsEffectivelyVisible && control.Focusable)
            control.Focus(NavigationMethod.Unspecified);
        previousFocus = null;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        CloseDeferred();
    }
}
