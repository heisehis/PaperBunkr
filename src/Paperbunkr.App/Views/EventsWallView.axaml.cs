using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class EventsWallView : UserControl
{
    public EventsWallView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ContinuityScreenViewModel vm)
            {
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ContinuityScreenViewModel.WallType))
                    {
                        MarkType(vm.WallType);
                    }
                };
                MarkType(vm.WallType);
            }
        };
        AttachedToVisualTree += (_, _) => MarkType((DataContext as ContinuityScreenViewModel)?.WallType ?? "All types");
    }

    private void MarkType(string type)
    {
        foreach (var chip in this.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("filterChip")))
        {
            chip.Classes.Set("on", chip.Content as string == type);
        }
    }

    private void OnTypeClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ContinuityScreenViewModel vm && sender is Button { Content: string type })
        {
            vm.WallType = type;
        }
    }

    private void OnSortClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ContinuityScreenViewModel vm && sender is MenuItem { Header: string header })
        {
            vm.WallSort = header switch
            {
                "Year" => EventWallSort.Year,
                "Most issues" => EventWallSort.MostIssues,
                "Closest to done" => EventWallSort.ClosestToDone,
                _ => EventWallSort.Name,
            };
        }
    }

    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window { DataContext: MainViewModel main } && DataContext is ContinuityScreenViewModel vm)
        {
            main.OpenNewEventDialogCommand.Execute(vm.IsContinuityKind ? "Continuity" : "Event");
        }
    }
}
