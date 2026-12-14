using System.ComponentModel;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Services.Input;

namespace Paperbunkr.App.Scraper;

public partial class ComicVineMatchReviewDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => (DataContext as ComicVineMatchReviewDialogViewModel)?.Title;

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => false;

    public object? TakeModalFooter() => Paperbunkr.App.Controls.ModalChrome.Detach(ModalFooterPanel, DataContext);

    private readonly AttachedInputRegistration _input;
    private ComicVineMatchReviewDialogViewModel? _viewModel;

    public ComicVineMatchReviewDialogView()
    {
        InitializeComponent();

        SkipButton.AddHandler(PointerPressedEvent, OnSkipPointerPressed, RoutingStrategies.Tunnel);
        SkipButton.AddHandler(KeyDownEvent, OnSkipKeyDown, RoutingStrategies.Tunnel);
        _input = new AttachedInputRegistration(this, InputScope.ScrapeMatch, OnInputAction, service: InputServiceLocator.Current, focusRoot: () => this);
        DataContextChanged += (_, _) => Attach(DataContext as ComicVineMatchReviewDialogViewModel);
    }

    public IInputService InputService
    {
        get => _input.Service;
        set => _input.Service = value;
    }

    private void Attach(ComicVineMatchReviewDialogViewModel? viewModel)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            foreach (var column in _viewModel.Columns)
            {
                column.PropertyChanged -= OnColumnPropertyChanged;
            }
        }

        _viewModel = viewModel;
        if (viewModel is null)
        {
            return;
        }

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        foreach (var column in viewModel.Columns)
        {
            column.PropertyChanged += OnColumnPropertyChanged;
        }

        ApplyColumnVisibility();
    }

    private void OnColumnPropertyChanged(object? sender, PropertyChangedEventArgs e) => ApplyColumnVisibility();

    private void ApplyColumnVisibility()
    {
        if (_viewModel is null)
        {
            return;
        }

        foreach (var column in CandidateGrid.Columns)
        {
            if (column.Tag is string key)
            {
                column.IsVisible = _viewModel.IsColumnVisible(key);
            }
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ComicVineMatchReviewDialogViewModel.ExpandedCandidate))
        {
            foreach (var row in CandidateGrid.GetVisualDescendants().OfType<DataGridRow>())
            {
                row.AreDetailsVisible = row.DataContext is ComicVineMatchCandidateViewModel { IsExpanded: true };
            }
        }
        else if (e.PropertyName == nameof(ComicVineMatchReviewDialogViewModel.SelectedCandidate) && _viewModel?.SelectedCandidate is { } selected
            && _viewModel.IsListView)
        {
            CandidateGrid.ScrollIntoView(selected, null);
        }
    }

    private void OnCandidateRowLoading(object? sender, DataGridRowEventArgs e)
    {
        var candidate = e.Row.DataContext as ComicVineMatchCandidateViewModel;
        e.Row.Classes.Set("unlikely", candidate?.IsUnlikely == true);
        e.Row.AreDetailsVisible = candidate?.IsExpanded == true;
        AutomationProperties.SetHelpText(e.Row, candidate?.ScoreHelpText);
    }

    private void OnInputAction(InputActionEventArgs e)
    {
        if (_viewModel is not { } vm || e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.ScrapeMatchNext:
                vm.MoveSelection(1);
                e.Handled = true;
                break;
            case InputActionIds.ScrapeMatchPrevious:
                vm.MoveSelection(-1);
                e.Handled = true;
                break;
            case InputActionIds.ScrapeMatchExpand:
                vm.ExpandSelected();
                e.Handled = true;
                break;
            case InputActionIds.ScrapeMatchCollapse:
                vm.CollapseExpanded();
                e.Handled = true;
                break;
            case InputActionIds.ScrapeMatchAccept when vm.ConfirmCommand.CanExecute(null):
                Dispatcher.UIThread.Post(() => vm.ConfirmCommand.Execute(null));
                e.Handled = true;
                break;
        }
    }

    private void OnSkipPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not ComicVineMatchReviewDialogViewModel vm)
        {
            return;
        }

        if (!e.GetCurrentPoint(SkipButton).Properties.IsLeftButtonPressed)
        {
            return;
        }

        bool permanently = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        e.Handled = true;

        Dispatcher.UIThread.Post(() =>
        {
            if (permanently)
            {
                vm.SkipPermanentlyCommand.Execute(null);
            }
            else
            {
                vm.SkipCommand.Execute(null);
            }
        });
    }

    private void OnSkipKeyDown(object? sender, KeyEventArgs e)
    {
        if ((e.Key is Key.Space or Key.Enter) && DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() => vm.SkipCommand.Execute(null));
        }
    }

    private void OnSkipPointerMoved(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        }
    }

    private void OnSkipPointerExited(object? sender, PointerEventArgs e)
    {
        if (DataContext is ComicVineMatchReviewDialogViewModel vm)
        {
            vm.IsCtrlHeldOverSkip = false;
        }
    }
}
