using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class ReadingListsScreen : UserControl
{
    private readonly AttachedInputRegistration _screenInput;

    public IInputService InputService
    {
        get => _screenInput.Service;
        set => _screenInput.Service = value;
    }

    private bool InList(out ReadingListPageViewModel list)
    {
        if (DataContext is ReadingListsScreenViewModel { ShowListView: true } vm)
        {
            list = vm.List;
            return true;
        }

        list = null!;
        return false;
    }

    public ReadingListsScreen()
    {
        InitializeComponent();
        _screenInput = ScreenInput.Attach(this, InputScope.ReadingLists, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.NewItem] = () => TopLevel.GetTopLevel(this) is Window { DataContext: MainViewModel main }
                                             && main.OpenNewReadingListDialogCommand.CanExecute(null)
                                             && ScreenInput.Deferred(() => main.OpenNewReadingListDialogCommand.Execute(null)),
            [InputActionIds.ReadingEditOrder] = () => InList(out var l) && ScreenInput.Deferred(() => { if (l.IsEditing) l.EndEditCommand.Execute(null); else l.BeginEditCommand.Execute(null); }),
            [InputActionIds.ReadingAddIssues] = () => InList(out var l) && ScreenInput.Deferred(() => l.ToggleAddIssuesCommand.Execute(null)),
            [InputActionIds.ReadingToggleView] = () => InList(out var l) && ScreenInput.Deferred(() => l.SetViewModeCommand.Execute(l.IsPathMode ? "Covers" : "Path")),
            [InputActionIds.ReadingJumpNext] = () => InList(out var l) && ScreenInput.Deferred(l.RequestScrollToUpNext),
            [InputActionIds.ReadingPrevList] = () => InList(out var l) && ScreenInput.Deferred(() => l.StepList(-1)),
            [InputActionIds.ReadingNextList] = () => InList(out var l) && ScreenInput.Deferred(() => l.StepList(1)),
            [InputActionIds.ReadingRename] = () => InList(out var l) && ScreenInput.Deferred(() => l.BeginRenameListCommand.Execute(null)),
            [InputActionIds.Refresh] = () => DataContext is ReadingListsScreenViewModel vm && ScreenInput.Deferred(vm.RefreshSidebar),
        });
    }
}
