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

    internal bool HasBackRegistration => backRegistration is not null;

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
