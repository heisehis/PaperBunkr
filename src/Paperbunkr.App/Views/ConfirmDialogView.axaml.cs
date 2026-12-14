using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ConfirmDialogView : UserControl
{
    private ConfirmDialogViewModel? _vm;

    public ConfirmDialogView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm is not null)
            {
                _vm.PropertyChanged -= OnViewModelChanged;
            }

            _vm = DataContext as ConfirmDialogViewModel;
            if (_vm is not null)
            {
                _vm.PropertyChanged += OnViewModelChanged;
            }
        };
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConfirmDialogViewModel.IsOpen) && _vm is { IsOpen: true, IsDestructive: true, HasSecondary: true })
        {
            Dispatcher.UIThread.Post(() => SecondaryButton.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
        }
    }
}
