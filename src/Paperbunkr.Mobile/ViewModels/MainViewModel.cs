using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

public sealed partial class TabItemViewModel : ObservableObject
{
    public TabItemViewModel(MobileTab tab, string label, string iconKey, ICommand select)
    {
        Tab = tab;
        Label = label;
        IconKey = iconKey;
        SelectCommand = select;
    }

    public MobileTab Tab { get; }

    public string Label { get; }

    public string IconKey { get; }

    public ICommand SelectCommand { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Icon))]
    private bool isSelected;

    public Geometry? Icon =>
        Avalonia.Application.Current?.TryFindResource(IsSelected ? IconKey + "Filled" : IconKey, out var value) == true ? value as Geometry : null;
}

public sealed class MainViewModel : ObservableObject, INavigationHost
{
    private readonly Func<object>? createSettings;

    public MainViewModel(INavigationService navigation, Func<object>? createSettings = null)
    {
        Navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        this.createSettings = createSettings;
        OpenSettingsCommand = new RelayCommand(OpenSettings, () => createSettings is not null);
        foreach (var tab in Navigation.Tabs)
            TabItems.Add(CreateTabItem(tab));
        Navigation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(INavigationService.Current) or nameof(INavigationService.CurrentTab)
                or nameof(INavigationService.HasOverlay))
                Refresh();
        };
        ((INotifyCollectionChanged)Navigation.Tabs).CollectionChanged += (_, _) =>
        {
            TabItems.Clear();
            foreach (var tab in Navigation.Tabs)
                TabItems.Add(CreateTabItem(tab));
            Refresh();
        };
        Refresh();
    }

    public INavigationService Navigation { get; }

    public ICommand OpenSettingsCommand { get; }

    public ObservableCollection<TabItemViewModel> TabItems { get; } = new();

    public bool ShowAppHeader => !Navigation.HasOverlay && Navigation.Current is not (WelcomeViewModel or SettingsViewModel);

    public bool ShowSettingsButton => createSettings is not null;

    public string HeaderTitle => Navigation.CurrentTab switch
    {
        MobileTab.Home => "Home",
        MobileTab.Lists => "Lists",
        MobileTab.Insights => "Insights",
        _ => "Library",
    };

    public bool ShowTabBar => Navigation.Tabs.Count > 1 && !Navigation.HasOverlay && Navigation.Current is not WelcomeViewModel;

    private void OpenSettings()
    {
        if (createSettings is null || Navigation.Current is SettingsViewModel)
            return;
        Navigation.NavigateTo(createSettings());
    }

    private TabItemViewModel CreateTabItem(MobileTab tab)
    {
        var (label, icon) = tab switch
        {
            MobileTab.Home => ("Home", "PbIconHome"),
            MobileTab.Lists => ("Lists", "PbIconList"),
            MobileTab.Insights => ("Insights", "PbIconInsights"),
            _ => ("Library", "PbIconLibrary"),
        };
        return new TabItemViewModel(tab, label, icon, new RelayCommand(() => Navigation.SelectTab(tab)));
    }

    private void Refresh()
    {
        foreach (var item in TabItems)
            item.IsSelected = item.Tab == Navigation.CurrentTab;
        OnPropertyChanged(nameof(ShowAppHeader));
        OnPropertyChanged(nameof(ShowTabBar));
        OnPropertyChanged(nameof(HeaderTitle));
    }
}

public sealed class LibraryPlaceholderViewModel
{
}
