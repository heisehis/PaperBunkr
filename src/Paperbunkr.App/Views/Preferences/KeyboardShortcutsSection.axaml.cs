using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Preferences;

public partial class KeyboardShortcutsSection : UserControl
{
    private const double NarrowWidth = 760;

    private const double StackedListHeight = 320;

    private PreferencesScreenViewModel? _vm;
    private bool? _narrow;

    public KeyboardShortcutsSection()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyLayout(e.NewSize.Width < NarrowWidth);
        DataContextChanged += OnDataContextChanged;

        AddHandler(GotFocusEvent, OnRowGotFocus);

        GroupList.AddHandler(KeyDownEvent, OnListKeyDownTunnel, RoutingStrategies.Tunnel);

        PaneScroll.AddHandler(KeyDownEvent, OnPaneKeyDown);
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null)
        {
            _vm.Shortcuts.PropertyChanged -= OnEditorPropertyChanged;
        }

        _vm = DataContext as PreferencesScreenViewModel;
        if (_vm is not null)
        {
            _vm.Shortcuts.PropertyChanged += OnEditorPropertyChanged;
        }
    }

    private void ApplyLayout(bool narrow)
    {
        if (_narrow == narrow)
        {
            return;
        }

        _narrow = narrow;
        if (narrow)
        {
            Body.ColumnDefinitions = new ColumnDefinitions("*");
            Body.RowDefinitions = new RowDefinitions("Auto,16,Auto");
            SetCell(ListPanel, row: 0, column: 0);
            SetCell(PanePanel, row: 2, column: 0);
            ListScroll.Height = StackedListHeight;
            PageScroll.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        }
        else
        {
            Body.RowDefinitions = new RowDefinitions("*");
            Body.ColumnDefinitions = new ColumnDefinitions("*,16,1.3*");
            SetCell(ListPanel, row: 0, column: 0);
            SetCell(PanePanel, row: 0, column: 2);
            ListScroll.Height = double.NaN;
            PageScroll.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        }
    }

    private static void SetCell(Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
    }

    private void OnRowGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_vm is not null && e.Source is Button { DataContext: ShortcutRowViewModel row } button && button.Classes.Contains("ksRow"))
        {
            _vm.Shortcuts.SelectRow(row);
        }
    }

    private void OnListKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || e.Source is not Visual source || source.FindAncestorOfType<Button>(includeSelf: true) is not { } button
            || !button.Classes.Contains("ksRow"))
        {
            return;
        }

        if (e.Key == Key.Right)
        {
            e.Handled = FocusReclaimer.FocusFirstButton(PaneScroll);
        }
        else if (e.Key is Key.Up or Key.Down)
        {
            var rows = GroupList.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("ksRow") && b.IsEffectivelyVisible).ToList();
            int step = e.Key == Key.Down ? 1 : -1;
            int target = rows.IndexOf(button) + step;
            if (target >= 0 && target < rows.Count)
            {
                rows[target].Focus(NavigationMethod.Directional);
                rows[target].BringIntoView();
                e.Handled = true;
            }
            else if (target < 0)
            {
                SearchBox.Focus(NavigationMethod.Directional);
                e.Handled = true;
            }
        }
    }

    private void OnPaneKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Left || e.KeyModifiers != KeyModifiers.None || e.Source is not Visual source
            || source.GetSelfAndVisualAncestors().Any(a => a is BindingCaptureBox or TextBox))
        {
            return;
        }

        e.Handled = FocusSelectedRow();
    }

    private void OnEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ShortcutsEditorViewModel.SelectedRow))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (FindSelectedRowButton() is not { } button)
            {
                return;
            }

            button.BringIntoView();
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null)
            {
                button.Focus(NavigationMethod.Directional);
            }
        }, DispatcherPriority.Background);
    }

    private bool FocusSelectedRow()
    {
        if (FindSelectedRowButton() is not { } button)
        {
            return false;
        }

        button.Focus(NavigationMethod.Directional);
        return true;
    }

    private Button? FindSelectedRowButton() =>
        GroupList.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("ksRow") && ReferenceEquals(b.DataContext, _vm?.Shortcuts.SelectedRow));
}
