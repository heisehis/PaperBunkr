using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FluentIcons.Avalonia;
using Paperbunkr.App.ContextMenus;

namespace Paperbunkr.App.Controls;

public sealed class ContextMenuHost
{
    private ContextMenuHost()
    {
    }

    public static readonly AttachedProperty<IContextMenuProvider?> ProviderProperty =
        AvaloniaProperty.RegisterAttached<ContextMenuHost, Control, IContextMenuProvider?>("Provider");

    private static readonly ConditionalWeakTable<Control, HostState> s_state = new();

    static ContextMenuHost()
    {
        ProviderProperty.Changed.AddClassHandler<Control>(OnProviderChanged);
        ShowOnClickProperty.Changed.AddClassHandler<Button>((button, e) =>
        {
            button.Click -= OnShowOnClick;
            if (e.NewValue is true)
            {
                button.Click += OnShowOnClick;
            }
        });
    }

    public static readonly AttachedProperty<bool> ShowOnClickProperty =
        AvaloniaProperty.RegisterAttached<ContextMenuHost, Button, bool>("ShowOnClick");

    public static void SetShowOnClick(Button target, bool value) => target.SetValue(ShowOnClickProperty, value);

    public static bool GetShowOnClick(Button target) => target.GetValue(ShowOnClickProperty);

    public static bool ShowForAnchor(Control anchor)
    {
        foreach (var ancestor in anchor.GetSelfAndVisualAncestors().OfType<Control>())
        {
            if (!s_state.TryGetValue(ancestor, out var state) || !TryBuildEntries(state, anchor, out var entries))
            {
                continue;
            }

            var flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
            if (HeadingFor(state, anchor) is { } heading)
            {
                flyout.Items.Add(HeadingItem(heading));
                flyout.Items.Add(new Separator());
            }

            foreach (var item in Build(entries))
            {
                flyout.Items.Add(item);
            }

            flyout.ShowAt(anchor);
            return true;
        }

        return false;
    }

    public static void SetProvider(Control target, IContextMenuProvider? value) =>
        target.SetValue(ProviderProperty, value);

    public static IContextMenuProvider? GetProvider(Control target) =>
        target.GetValue(ProviderProperty);

    private static void OnShowOnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && ShowForAnchor(button))
        {
            e.Handled = true;
        }
    }

    private static void OnProviderChanged(Control host, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is not IContextMenuProvider provider)
        {
            return;
        }

        if (s_state.TryGetValue(host, out var existing))
        {
            existing.Provider = provider;
            return;
        }

        var state = new HostState { Provider = provider };
        host.AddHandler(InputElement.PointerReleasedEvent, (_, pe) => OnPointerReleased(host, state, pe),
            RoutingStrategies.Bubble, handledEventsToo: true);
        host.AddHandler(InputElement.KeyDownEvent, (_, ke) => OnKeyDown(host, state, ke),
            RoutingStrategies.Bubble, handledEventsToo: true);
        s_state.Add(host, state);
    }

    public static void ShowMenu(Control anchor, IEnumerable<ContextMenuEntry> entries)
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach (var item in Build(entries))
        {
            flyout.Items.Add(item);
        }

        flyout.ShowAt(anchor);
    }

    public static void ShowMenuAtPointer(Control host, IEnumerable<ContextMenuEntry> entries)
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.Pointer };
        foreach (var item in Build(entries))
        {
            flyout.Items.Add(item);
        }

        flyout.ShowAt(host, showAtPointer: true);
    }

    private static void OnPointerReleased(Control host, HostState state, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Right)
        {
            return;
        }

        if (!TryBuildEntries(state, e.Source as Visual, out var entries))
        {
            return;
        }

        var flyout = new MenuFlyout { Placement = PlacementMode.Pointer };
        var heading = HeadingFor(state, e.Source as Visual);
        if (heading is not null)
        {
            flyout.Items.Add(HeadingItem(heading));
            flyout.Items.Add(new Separator());
        }

        var quick = entries.Where(entry => entry.QuickLabel is not null).ToList();
        if (quick.Count > 0)
        {
            flyout.Items.Add(QuickRow(quick, flyout));
            flyout.Items.Add(new Separator());
        }

        foreach (var item in Build(quick.Count > 0 ? ContextMenuEntry.Compact(entries.Where(entry => entry.QuickLabel is null)) : entries))
        {
            flyout.Items.Add(item);
        }

        e.Handled = true;
        flyout.ShowAt(host, showAtPointer: true);
    }

    private static void OnKeyDown(Control host, HostState state, KeyEventArgs e)
    {
        bool isMenuGesture = e.Key == Key.Apps || (e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift);
        if (!isMenuGesture)
        {
            return;
        }

        if (TopLevel.GetTopLevel(host)?.FocusManager?.GetFocusedElement() is not Control focused)
        {
            return;
        }

        if (!TryBuildEntries(state, focused, out var entries))
        {
            return;
        }

        var flyout = new MenuFlyout();
        foreach (var item in Build(entries))
        {
            flyout.Items.Add(item);
        }

        e.Handled = true;
        flyout.ShowAt(focused);
    }

    private static bool TryBuildEntries(HostState state, Visual? source, out IReadOnlyList<ContextMenuEntry> entries)
    {
        IReadOnlyList<ContextMenuEntry>? found = null;
        foreach (var candidate in DataContextChain(source))
        {
            found = state.Provider.BuildContextMenu(candidate);
            if (found is { Count: > 0 })
            {
                break;
            }
        }

        found ??= state.Provider.BuildContextMenu(null);
        entries = found ?? System.Array.Empty<ContextMenuEntry>();
        return found is { Count: > 0 };
    }

    private static ContextMenuHeading? HeadingFor(HostState state, Visual? source)
    {
        if (state.Provider is not IContextMenuHeadingProvider headings)
        {
            return null;
        }

        return DataContextChain(source).Select(headings.BuildContextMenuHeading).FirstOrDefault(heading => heading is not null);
    }

    private static MenuItem HeadingItem(ContextMenuHeading heading)
    {
        var text = new StackPanel { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Spacing = 4 };
        text.Children.Add(new TextBlock { Text = heading.Title, FontWeight = Avalonia.Media.FontWeight.SemiBold });
        text.Children.Add(new TextBlock { Text = heading.Subtitle, Classes = { "pbTextCaption" } });
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12 };
        if (heading.Image is not null)
        {
            row.Children.Add(new Image { Source = heading.Image, Width = 32, Height = 48, Stretch = Avalonia.Media.Stretch.UniformToFill });
        }

        row.Children.Add(text);
        return new MenuItem { Header = row, IsHitTestVisible = false, Focusable = false };
    }

    private static MenuItem QuickRow(IReadOnlyList<ContextMenuEntry> quick, MenuFlyout flyout)
    {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4 };
        foreach (var entry in quick)
        {
            var content = new StackPanel { Spacing = 4 };
            if (entry.Icon is { } symbol)
            {
                content.Children.Add(new SymbolIcon { Symbol = symbol, FontSize = 16, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            }

            content.Children.Add(new TextBlock { Text = entry.QuickLabel, Classes = { "pbTextCaption" }, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            var button = new Button
            {
                Classes = { "readerPill" },
                MinWidth = 56,
                Padding = new Thickness(8, 4),
                IsEnabled = entry.IsEnabled,
                Content = content,
            };
            Avalonia.Automation.AutomationProperties.SetName(button, entry.Header);
            button.Click += (_, _) =>
            {
                flyout.Hide();
                if (entry.Command?.CanExecute(entry.CommandParameter) == true)
                {
                    entry.Command.Execute(entry.CommandParameter);
                }
            };
            row.Children.Add(button);
        }

        return new MenuItem { Header = row, StaysOpenOnClick = true, Classes = { "quickRow" } };
    }

    private static IEnumerable<object> DataContextChain(Visual? source)
    {
        if (source is null)
        {
            yield break;
        }

        object? last = null;
        foreach (var visual in source.GetSelfAndVisualAncestors())
        {
            if (visual is StyledElement { DataContext: { } dc } && !ReferenceEquals(dc, last))
            {
                last = dc;
                yield return dc;
            }
        }
    }

    private static IEnumerable<Control> Build(IEnumerable<ContextMenuEntry> entries)
    {
        foreach (var entry in entries)
        {
            if (entry.IsSeparator)
            {
                yield return new Separator();
                continue;
            }

            var item = new MenuItem
            {
                Header = entry.Header,
                Command = entry.Command,
                CommandParameter = entry.CommandParameter,
                IsEnabled = entry.IsEnabled,
            };

            if (entry.IsChecked)
            {
                item.ToggleType = MenuItemToggleType.CheckBox;
                item.IsChecked = true;
            }
            else if (entry.Icon is { } symbol)
            {
                item.Icon = new SymbolIcon { Symbol = symbol, FontSize = 16 };
            }

            if (entry.IsDanger)
            {
                item.Classes.Add("danger");
            }

            string? gestureText = !string.IsNullOrWhiteSpace(entry.InputGesture)
                ? entry.InputGesture
                : (entry.ActionId ?? Paperbunkr.App.Services.Input.ShortcutHints.ActionForHeader(entry.Header)) is { } actionId ? Paperbunkr.App.Services.Input.ShortcutHints.Text(actionId) : null;
            if (!string.IsNullOrWhiteSpace(gestureText) &&
                TryParseGesture(gestureText!, out var gesture))
            {
                item.InputGesture = gesture;
            }

            if (entry.Children is { Count: > 0 } children)
            {
                foreach (var child in Build(children))
                {
                    item.Items.Add(child);
                }
            }

            yield return item;
        }
    }

    private static bool TryParseGesture(string text, out KeyGesture? gesture)
    {
        int plus = text.LastIndexOf('+');
        string last = plus < 0 ? text : text[(plus + 1)..];
        if ((last.Length == 1 && char.IsDigit(last[0])) || text.Contains('…'))
        {
            gesture = null;
            return false;
        }

        try
        {
            gesture = KeyGesture.Parse(text);
            return true;
        }
        catch (Exception)
        {
            gesture = null;
            return false;
        }
    }

    private sealed class HostState
    {
        public IContextMenuProvider Provider = null!;
    }
}
