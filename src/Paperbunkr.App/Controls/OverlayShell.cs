using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public class OverlayShell : ContentControl
{
    private static readonly List<OverlayShell> OpenShells = new();

    public static bool LastInputWasKeyboard { get; set; }
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<OverlayShell, bool>(nameof(IsOpen));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<OverlayShell, ICommand?>(nameof(CloseCommand));

    public static readonly StyledProperty<bool> AllowDismissProperty =
        AvaloniaProperty.Register<OverlayShell, bool>(nameof(AllowDismiss), defaultValue: true);

    public static readonly StyledProperty<string?> CloseButtonAutomationIdProperty =
        AvaloniaProperty.Register<OverlayShell, string?>(nameof(CloseButtonAutomationId));

    public static readonly StyledProperty<HorizontalAlignment> ContentHorizontalAlignmentProperty =
        AvaloniaProperty.Register<OverlayShell, HorizontalAlignment>(nameof(ContentHorizontalAlignment), defaultValue: HorizontalAlignment.Center);

    public static readonly StyledProperty<VerticalAlignment> ContentVerticalAlignmentProperty =
        AvaloniaProperty.Register<OverlayShell, VerticalAlignment>(nameof(ContentVerticalAlignment), defaultValue: VerticalAlignment.Center);

    public static readonly StyledProperty<bool> ShowCloseButtonProperty =
        AvaloniaProperty.Register<OverlayShell, bool>(nameof(ShowCloseButton), defaultValue: true);

    private Border? _scrim;
    private bool _deferredContentRealized;
    internal static Func<Action, TimeSpan, IDisposable> ScheduleAfter
    {
        get => Reveal.ScheduleAfter;
        set => Reveal.ScheduleAfter = value;
    }

    public OverlayShell()
    {
        AddHandler(KeyDownEvent, OnShellKeyDown, RoutingStrategies.Bubble);

        IsVisible = IsOpen;
        Classes.Set("open", IsOpen);
    }

    public bool IsClosing => Reveal.IsClosing(this);

    public static readonly StyledProperty<bool> DeferContentProperty =
        AvaloniaProperty.Register<OverlayShell, bool>(nameof(DeferContent));

    public bool DeferContent
    {
        get => GetValue(DeferContentProperty);
        set => SetValue(DeferContentProperty, value);
    }

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public bool AllowDismiss
    {
        get => GetValue(AllowDismissProperty);
        set => SetValue(AllowDismissProperty, value);
    }

    public string? CloseButtonAutomationId
    {
        get => GetValue(CloseButtonAutomationIdProperty);
        set => SetValue(CloseButtonAutomationIdProperty, value);
    }

    public HorizontalAlignment ContentHorizontalAlignment
    {
        get => GetValue(ContentHorizontalAlignmentProperty);
        set => SetValue(ContentHorizontalAlignmentProperty, value);
    }

    public VerticalAlignment ContentVerticalAlignment
    {
        get => GetValue(ContentVerticalAlignmentProperty);
        set => SetValue(ContentVerticalAlignmentProperty, value);
    }

    public bool ShowCloseButton
    {
        get => GetValue(ShowCloseButtonProperty);
        set => SetValue(ShowCloseButtonProperty, value);
    }

    static OverlayShell()
    {
        IsOpenProperty.Changed.AddClassHandler<OverlayShell>((shell, e) => shell.OnIsOpenChanged((bool)e.NewValue!));
    }

    private void OnIsOpenChanged(bool open)
    {
        ApplyReveal(open);
        OpenShells.Remove(this);
        if (!open)
        {
            return;
        }

        OpenShells.Add(this);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        Dispatcher.UIThread.Post(() =>
        {
            if (IsOpen && !IsClosing && !ContainsFocus())
            {
                FocusInitial(LastInputWasKeyboard ? NavigationMethod.Tab : NavigationMethod.Unspecified);
            }
        }, DispatcherPriority.Loaded);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (IsOpen && !OpenShells.Contains(this))
        {
            OpenShells.Add(this);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        OpenShells.Remove(this);
    }

    public static OverlayShell? TopmostOpen(TopLevel? top)
    {
        if (top is null)
        {
            return null;
        }

        for (int i = OpenShells.Count - 1; i >= 0; i--)
        {
            if (OpenShells[i] is var shell && shell.IsLive(top))
            {
                return shell;
            }
        }

        return null;
    }

    private bool IsLive(TopLevel top) => IsOpen && !IsClosing && IsEffectivelyVisible && ReferenceEquals(TopLevel.GetTopLevel(this), top);

    public bool Contains(object? element) => IsWithin(this, element);

    public bool ContainsFocus() => Contains(TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement());

    public static bool IsWithin(Visual region, object? element)
    {
        var current = element as Visual;
        while (current is not null)
        {
            if (ReferenceEquals(current, region))
            {
                return true;
            }

            current = current is OverlayPopupHost or PopupRoot
                ? ((StyledElement)current).Parent as Visual ?? current.GetVisualParent()
                : current.GetVisualParent();
        }

        return false;
    }

    public static bool IsInsideAnyOpen(TopLevel top, object? element) => OpenShells.Any(s => s.IsLive(top) && s.Contains(element));

    public static bool TryRedirectKey(TopLevel top, Key key, KeyModifiers modifiers)
    {
        if ((modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0
            || key is not (Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown or Key.Enter or Key.Space)
            || TopmostOpen(top) is not { } shell
            || IsInsideAnyOpen(top, top.FocusManager?.GetFocusedElement()))
        {
            return false;
        }

        return shell.FocusInitial(NavigationMethod.Tab);
    }

    public bool FocusInitial(NavigationMethod method)
    {
        var candidates = this.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.IsTabStop && c.IsEffectivelyEnabled && c.IsEffectivelyVisible && c.Bounds.Width > 0)
            .ToList();
        var target = candidates.FirstOrDefault(c => !IsChromeCloseButton(c)) ?? candidates.FirstOrDefault();
        if (target is null)
        {
            return false;
        }

        target.Focus(method);
        target.BringIntoView();
        return true;
    }

    private static bool IsChromeCloseButton(Control control) => control is Button && control.TemplatedParent is OverlayShell or DialogCard;

    private void OnShellKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !IsOpen || IsClosing || e.KeyModifiers != KeyModifiers.None || e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))
        {
            return;
        }

        if (e.Source is Visual source && this.IsVisualAncestorOf(source))
        {
            Paperbunkr.App.Views.FocusReclaimer.TryMoveDirectionally(this, e);
        }

        e.Handled = true;
    }

    private void ApplyReveal(bool open) =>
        Reveal.Apply(this, open, beforeOpenClass: () =>
        {
            if (DeferContent && !_deferredContentRealized)
            {
                _deferredContentRealized = true;
                Content ??= DataContext;
            }
        });

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_scrim is not null)
        {
            _scrim.PointerPressed -= OnScrimPointerPressed;
        }

        _scrim = e.NameScope.Find<Border>("PART_Scrim");
        if (_scrim is not null)
        {
            _scrim.PointerPressed += OnScrimPointerPressed;
        }
    }

    private void OnScrimPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ShouldCloseFromScrimClick(e.Source, _scrim))
        {
            RequestCloseFromScrim();
        }
    }

    internal static bool ShouldCloseFromScrimClick(object? eventSource, Border? scrim) =>
        scrim is not null && ReferenceEquals(eventSource, scrim);

    internal void RequestCloseFromScrim()
    {
        if (AllowDismiss && CloseCommand?.CanExecute(null) == true)
        {
            CloseCommand.Execute(null);
        }
    }
}
