using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class DetailSelectionBar : UserControl
{
    public DetailSelectionBar() => InitializeComponent();

    private void With(Action<DetailTabsViewModel, IssueCardSample> action)
    {
        if (DataContext is DetailTabsViewModel { FirstSelectedCard: { } card } viewModel)
        {
            action(viewModel, card);
        }
    }

    private void OnReadClick(object? sender, RoutedEventArgs e) => With((vm, card) => vm.OpenIssue(card));

    private void OnMarkReadClick(object? sender, RoutedEventArgs e) => With((vm, _) => vm.SetSelectedReadState(true));

    private void OnMarkUnreadClick(object? sender, RoutedEventArgs e) => With((vm, _) => vm.SetSelectedReadState(false));

    private void OnEditClick(object? sender, RoutedEventArgs e) => With((vm, card) => vm.EditIssuePropertiesCommand.Execute(card));

    private void OnScrapeClick(object? sender, RoutedEventArgs e) => With((vm, card) => vm.ScrapeIssueCommand.Execute(card));

    private void OnRateClick(object? sender, RoutedEventArgs e) => With((vm, card) => vm.QuickRateCommand.Execute(card));

    private void OnMoreClick(object? sender, RoutedEventArgs e) => With((vm, card) =>
    {
        if (sender is Control button && vm.MenuFor(card) is { Count: > 0 } entries)
        {
            ContextMenuHost.ShowMenu(button, entries);
        }
    });
}
