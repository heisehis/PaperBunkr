using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.History;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Insights;

public partial class InsightsHistoryView : UserControl
{
    private const double StackedBelow = 940;

    public InsightsHistoryView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Arrange(e.NewSize.Width);
        AddHandler(KeyDownEvent, OnRowKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnRowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None
            || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Button focused
            || !focused.Classes.Contains("historyRow")
            || focused.DataContext is not HistoryRowItem item
            || DataContext is not HistoryTabViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Delete)
        {
            var next = Neighbour(vm, item, 1) ?? Neighbour(vm, item, -1);
            e.Handled = true;
            Dispatcher.UIThread.Post(() =>
            {
                vm.RemoveRowCommand.Execute(item);
                if (next is not null)
                {
                    Dispatcher.UIThread.Post(() => FocusRow(next.Row.GroupKey), DispatcherPriority.Background);
                }
            });
        }
        else if (e.Key is Key.Up or Key.Down && Neighbour(vm, item, e.Key == Key.Down ? 1 : -1) is { } target)
        {
            e.Handled = true;
            Rows.ScrollIntoView(target);
            Dispatcher.UIThread.Post(() => FocusRow(target.Row.GroupKey), DispatcherPriority.Background);
        }
    }

    private static HistoryRowItem? Neighbour(HistoryTabViewModel vm, HistoryRowItem from, int step)
    {
        for (int i = vm.Items.IndexOf(from) + step; i >= 0 && i < vm.Items.Count; i += step)
        {
            if (vm.Items[i] is HistoryRowItem row)
            {
                return row;
            }
        }

        return null;
    }

    private void FocusRow(ReadingHistoryGroupKey key)
    {
        var button = Rows.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(b => b.Classes.Contains("historyRow") && b.DataContext is HistoryRowItem row && row.Row.GroupKey == key);
        button?.Focus(NavigationMethod.Directional);
    }

    private void Arrange(double width)
    {
        bool stacked = width < StackedBelow;
        Layout.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "*,304");
        Grid.SetColumn(MilestonePane, stacked ? 0 : 1);
        Grid.SetRow(MilestonePane, stacked ? 1 : 0);
        MilestonePane.MaxHeight = stacked ? 240 : double.PositiveInfinity;
    }

    private void OnRowMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HistoryRowItem item } button
            && DataContext is HistoryTabViewModel vm
            && vm.BuildContextMenu(item) is { } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    }
}
