using Avalonia.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class CompareScreen : UserControl
{
    private readonly AttachedInputRegistration _compareInput;

    public CompareScreen()
    {
        InitializeComponent();
        Focusable = true;
        FocusAdorner = null;
        _compareInput = new AttachedInputRegistration(this, InputScope.Compare, OnCompareInputAction, service: InputServiceLocator.Current, focusRoot: () => this);
        AttachedToVisualTree += (_, _) => Focus();
    }

    public IInputService InputService
    {
        get => _compareInput.Service;
        set => _compareInput.Service = value;
    }

    private void OnCompareInputAction(InputActionEventArgs e)
    {
        if (DataContext is not CompareScreenViewModel vm || e.Modifiers != Avalonia.Input.KeyModifiers.None)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.CompareNextPage:
                vm.NextPageCommand.Execute(null);
                break;
            case InputActionIds.ComparePreviousPage:
                vm.PreviousPageCommand.Execute(null);
                break;
            case InputActionIds.CompareFirstPage:
                vm.GoToFirstPageCommand.Execute(null);
                break;
            case InputActionIds.CompareFlip:
                vm.FlipCommand.Execute(null);
                break;
            case InputActionIds.CompareToggleMode:
                vm.ToggleModeCommand.Execute(null);
                break;
            case InputActionIds.CompareResetView:
                vm.ResetViewCommand.Execute(null);
                break;
            case InputActionIds.CompareKeepA:
                vm.KeepACommand.Execute(null);
                break;
            case InputActionIds.CompareKeepB:
                vm.KeepBCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
