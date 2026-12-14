using Avalonia.Controls;
using Avalonia.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class CoverPickerView : UserControl
{
    public CoverPickerView() => InitializeComponent();

    private void OnCandidateEntered(object? sender, PointerEventArgs e)
    {
        if (DataContext is CoverPickerViewModel vm && (sender as Control)?.DataContext is CoverPickerCandidate candidate)
        {
            vm.Preview(candidate);
        }
    }

    private void OnCandidateExited(object? sender, PointerEventArgs e)
    {
        if (DataContext is CoverPickerViewModel vm)
        {
            vm.Preview(null);
        }
    }
}
