using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.EntityPages;

namespace Paperbunkr.App.Views;

public partial class MetadataEntityDetailScreenView : UserControl
{
    private readonly AttachedInputRegistration _input;
    private MetadataEntityDetailScreenViewModel? _viewModel;
    private string? _tintedPath;

    public IInputService InputService { get => _input.Service; set => _input.Service = value; }

    public MetadataEntityDetailScreenView()
    {
        InitializeComponent();
        _input = ScreenInput.Attach(this, InputScope.Cast, new Dictionary<string, Func<bool>>
        {
            [InputActionIds.Refresh] = () => Model is { IsLoading: false } vm && ScreenInput.Deferred(vm.Refresh),
            [InputActionIds.TabNext] = () => TabStrip.Step(this, 1),
            [InputActionIds.TabPrevious] = () => TabStrip.Step(this, -1),
            [InputActionIds.FocusSearch] = FocusSearch,
            [InputActionIds.CastContinue] = () => Run(vm => vm.PrimaryCommand.CanExecute(null), vm => vm.PrimaryCommand.Execute(null)),
            [InputActionIds.CastFlip] = () => Run(vm => vm.CanFlip, vm => vm.FlipCardCommand.Execute(null)),
            [InputActionIds.CastPin] = () => Run(vm => vm.CanPin, vm => vm.TogglePinCommand.Execute(null)),
            [InputActionIds.CastEdit] = () => Run(vm => vm.CanEdit, vm => vm.OpenEditCommand.Execute(null)),
            [InputActionIds.CastUnreadOnly] = () => Run(vm => !vm.IsPublisher, vm => { vm.SelectTab(vm.IsCreator ? EntityTabIds.Credits : EntityTabIds.Appearances); vm.UnreadOnly = !vm.UnreadOnly; }),
            [InputActionIds.CastNext] = () => Run(vm => !vm.IsPublisher, vm => vm.StepCast(1)),
            [InputActionIds.CastPrevious] = () => Run(vm => !vm.IsPublisher, vm => vm.StepCast(-1)),
            [InputActionIds.CastOpenIndex] = () => Run(_ => true, vm => vm.ShowCastCommand.Execute(null)),
            [InputActionIds.CastWant] = WantFocused,
            [InputActionIds.CastTab1] = () => SelectTab(0),
            [InputActionIds.CastTab2] = () => SelectTab(1),
            [InputActionIds.CastTab3] = () => SelectTab(2),
            [InputActionIds.CastTab4] = () => SelectTab(3),
            [InputActionIds.CastTab5] = () => SelectTab(4),
            [InputActionIds.CastTab6] = () => SelectTab(5),
        });
        DataContextChanged += (_, _) => Hook();
        PageScroller.ScrollChanged += (_, _) =>
        {
            if (Model is { } vm) vm.ScrollOffset = PageScroller.Offset.Y;
            StickTabs();
        };
        BioText.LayoutUpdated += (_, _) => MeasureBio();
    }

    private MetadataEntityDetailScreenViewModel? Model => DataContext as MetadataEntityDetailScreenViewModel;

    private bool Run(Func<MetadataEntityDetailScreenViewModel, bool> can, Action<MetadataEntityDetailScreenViewModel> act)
    {
        if (Model is not { IsLoading: false } vm || !can(vm)) return false;
        return ScreenInput.Deferred(() => act(vm));
    }

    private bool SelectTab(int index)
    {
        if (Model is not { } vm) return false;
        var visible = vm.Tabs.Where(t => t.IsVisible).ToList();
        if (index >= visible.Count) return false;
        return ScreenInput.Deferred(() => vm.SelectTab(visible[index].Id));
    }

    private bool FocusSearch()
    {
        if (Model is not { } vm || vm.IsPublisher) return false;
        return ScreenInput.Deferred(() =>
        {
            vm.SelectTab(vm.IsCreator ? EntityTabIds.Credits : EntityTabIds.Appearances);
            Dispatcher.UIThread.Post(() => AppearanceSearchBox.Focus(NavigationMethod.Tab), DispatcherPriority.Loaded);
        });
    }

    private bool WantFocused()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Control { DataContext: MissingItem item }) return false;
        return ScreenInput.Deferred(() => item.ToggleCommand.Execute(null));
    }

    private void Hook()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnModelChanged;
            _viewModel.ScrollRestoreRequested -= OnScrollRestore;
        }

        _viewModel = Model;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnModelChanged;
            _viewModel.ScrollRestoreRequested += OnScrollRestore;
        }
        BuildUnmerge();
        Retint();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MetadataEntityDetailScreenViewModel.MergedNames): BuildUnmerge(); break;
            case nameof(MetadataEntityDetailScreenViewModel.ImagePath):
            case nameof(MetadataEntityDetailScreenViewModel.ImageRevision): Retint(); break;
            case nameof(MetadataEntityDetailScreenViewModel.Name): PageScroller.Offset = default; break;
        }
    }

    private void OnScrollRestore(object? sender, double offset) =>
        Dispatcher.UIThread.Post(() => PageScroller.Offset = new Vector(0, offset), DispatcherPriority.Background);

    private void BuildUnmerge()
    {
        if (Model is not { } vm) return;
        UnmergeItem.ItemsSource = vm.MergedNames.Select(n => new MenuItem { Header = n, Command = vm.UnmergeCommand, CommandParameter = n }).ToList();
    }

    private async void Retint()
    {
        string? path = Model?.ImagePath;
        if (path == _tintedPath) return;
        _tintedPath = path;
        StageTint.Background = null;
        if (path is null) return;
        var colors = await System.Threading.Tasks.Task.Run(() =>
        {
            using var bitmap = EntityImageCache.Load(path);
            return CoverPalette.FromBitmap(bitmap);
        });
        if (_tintedPath != path || colors.Count == 0) return;
        var brush = new RadialGradientBrush
        {
            Center = new RelativePoint(0, 0, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0, 0, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.8, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(1.4, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(colors[0], 0));
        brush.GradientStops.Add(new GradientStop(new Color(0, colors[0].R, colors[0].G, colors[0].B), 1));
        StageTint.Background = brush;
    }

    private void MeasureBio()
    {
        if (Model is not { } vm) return;
        bool overflows = vm.ShowBio && (vm.IsDescriptionExpanded || BioText.TextLayout.TextLines.Any(l => l.HasCollapsed));
        if (BioToggle.IsVisible != overflows) BioToggle.IsVisible = overflows;
    }

    private void StickTabs()
    {
        double top = StickyBar.Bounds.Y;
        double lift = Math.Max(0, PageScroller.Offset.Y - top);
        StickyBar.RenderTransform = lift > 0 ? new TranslateTransform(0, lift) : null;
        bool stuck = lift > 0;
        StickyBar.Classes.Set("stuck", stuck);
        StickyMini.IsHitTestVisible = stuck;
        StickyMini.Opacity = stuck ? 1 : 0;
    }
}
