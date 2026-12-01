using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Services.Input;

public static class TextEntryMode
{
    private sealed class State
    {
        public bool Browsing;
        public bool EnteredFromBrowse;
        public bool WasReadOnly;
    }

    private static readonly ConditionalWeakTable<TextBox, State> States = new();
    private static bool _installed;

    [ThreadStatic]
    private static int _redirecting;

    public static bool IsRedirecting => _redirecting > 0;

    public static bool IsBrowsing(TextBox box) => States.TryGetValue(box, out var state) && state.Browsing;

    public static void Install()
    {
        if (_installed)
        {
            return;
        }

        _installed = true;
        InputElement.GotFocusEvent.AddClassHandler<TextBox>((box, e) =>
        {
            if (ReferenceEquals(e.Source, box) && e.NavigationMethod == NavigationMethod.Directional && !box.IsReadOnly && box.IsEnabled)
            {
                StartBrowsing(box);
            }
        });
        InputElement.LostFocusEvent.AddClassHandler<TextBox>((box, _) => Reset(box));
    }

    public static void StartBrowsing(TextBox box)
    {
        var state = States.GetOrCreateValue(box);
        if (!state.Browsing)
        {
            state.WasReadOnly = box.IsReadOnly;
            box.SetCurrentValue(TextBox.IsReadOnlyProperty, true);
        }

        state.Browsing = true;
        state.EnteredFromBrowse = false;
    }

    public static void StartEditing(TextBox box)
    {
        if (!States.TryGetValue(box, out var state) || !state.Browsing)
        {
            return;
        }

        box.SetCurrentValue(TextBox.IsReadOnlyProperty, state.WasReadOnly);
        state.Browsing = false;
        state.EnteredFromBrowse = true;
        box.CaretIndex = box.Text?.Length ?? 0;
    }

    private static void Reset(TextBox box)
    {
        if (!States.TryGetValue(box, out var state))
        {
            return;
        }

        if (state.Browsing)
        {
            box.SetCurrentValue(TextBox.IsReadOnlyProperty, state.WasReadOnly);
        }

        state.Browsing = false;
        state.EnteredFromBrowse = false;
    }

    public static bool HandleKeyDown(TopLevel top, KeyEventArgs e)
    {
        if (_redirecting > 0 || e.KeyModifiers != KeyModifiers.None || top.FocusManager?.GetFocusedElement() is not TextBox box)
        {
            return false;
        }

        if (States.TryGetValue(box, out var state) && state.Browsing)
        {
            if (e.Key is Key.Enter or Key.F2)
            {
                StartEditing(box);
                return true;
            }

            return IsArrow(e.Key) && Redirect(top, box, e.Key);
        }

        if (state is { EnteredFromBrowse: true } && e.Key == Key.Escape && !box.IsReadOnly)
        {
            StartBrowsing(box);
            return true;
        }

        if (box.IsReadOnly && IsArrow(e.Key) && !IsInsideOpenDropDown(box))
        {
            return Redirect(top, box, e.Key);
        }

        return false;
    }

    public static void HandlePointerPressed(TopLevel top)
    {
        if (top.FocusManager?.GetFocusedElement() is TextBox box && States.TryGetValue(box, out var state) && state.Browsing)
        {
            StartEditing(box);
        }
    }

    private static bool IsArrow(Key key) => key is Key.Left or Key.Right or Key.Up or Key.Down;

    private static bool IsInsideOpenDropDown(TextBox box)
    {
        for (var v = box.GetVisualParent(); v is not null; v = v.GetVisualParent())
        {
            if (v is SuggestBox suggest)
            {
                return suggest.IsDropDownOpen;
            }
        }

        return false;
    }

    private static bool Redirect(TopLevel top, TextBox box, Key key)
    {
        if (box.GetVisualParent() is not InputElement parent)
        {
            return false;
        }

        _redirecting++;
        try
        {
            var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = KeyModifiers.None, Source = parent, KeyDeviceType = KeyDeviceType.Keyboard };
            parent.RaiseEvent(args);
            if (!args.Handled)
            {
                UiNavigation.Move(top, key switch
                {
                    Key.Left => NavigationDirection.Left,
                    Key.Right => NavigationDirection.Right,
                    Key.Up => NavigationDirection.Up,
                    _ => NavigationDirection.Down,
                });
            }
        }
        finally
        {
            _redirecting--;
        }

        return true;
    }
}
