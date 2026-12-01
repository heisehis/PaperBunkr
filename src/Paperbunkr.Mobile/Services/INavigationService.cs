using System.ComponentModel;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.Mobile.Services;

public enum MobileTab
{
    Library,
    Home,
    Lists,
    Insights,
}

public interface INavigationService : INotifyPropertyChanged
{
    object Current { get; }

    MobileTab CurrentTab { get; }

    ReadOnlyObservableCollection<MobileTab> Tabs { get; }

    bool CanGoBack { get; }

    bool HasOverlay { get; }

    void NavigateTo(object page);

    void AddTab(MobileTab tab, object root);

    void SelectTab(MobileTab tab);

    void ReplaceTabRoot(MobileTab tab, object root);

    bool GoBack();

    IDisposable RegisterBackHandler(IBackHandler handler);

    IDisposable AttachBackButton(TopLevel topLevel);
}

public interface IBackHandler
{
    bool HandleBack();
}

public interface INavigationHost
{
    INavigationService Navigation { get; }
}

public interface INavigationLeaving
{
    void OnLeaving();
}

public interface IGlobalNavigationOverlay : INavigationLeaving
{
}

public interface ITabReselectHandler
{
    bool OnTabReselected();
}

public sealed partial class NavigationService : ObservableObject, INavigationService
{
    private readonly ObservableCollection<MobileTab> tabs = new() { MobileTab.Library };
    private readonly ReadOnlyObservableCollection<MobileTab> readOnlyTabs;
    private readonly Dictionary<MobileTab, List<object>> stacks = new();
    private readonly List<IBackHandler> backHandlers = new();
    private object? globalOverlay;
    private MobileTab currentTab = MobileTab.Library;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoBack))]
    private object current;

    public NavigationService(object root)
    {
        ArgumentNullException.ThrowIfNull(root);
        readOnlyTabs = new ReadOnlyObservableCollection<MobileTab>(tabs);
        stacks[MobileTab.Library] = new List<object> { root };
        current = root;
    }

    public MobileTab CurrentTab => currentTab;

    public ReadOnlyObservableCollection<MobileTab> Tabs => readOnlyTabs;

    public bool CanGoBack => backHandlers.Count != 0 || globalOverlay is not null || CurrentStack.Count > 1;

    public bool HasOverlay => globalOverlay is not null;

    public void NavigateTo(object page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page is IGlobalNavigationOverlay)
        {
            var replaced = globalOverlay;
            globalOverlay = page;
            Current = page;
            OnPropertyChanged(nameof(HasOverlay));
            if (replaced is not null && !ReferenceEquals(replaced, page))
                (replaced as INavigationLeaving)?.OnLeaving();
        }
        else
        {
            CurrentStack.Add(page);
            Current = page;
        }
        OnPropertyChanged(nameof(CanGoBack));
    }

    public void AddTab(MobileTab tab, object root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (stacks.ContainsKey(tab))
            throw new InvalidOperationException($"Tab {tab} already exists.");
        stacks.Add(tab, new List<object> { root });
        tabs.Add(tab);
        OnPropertyChanged(nameof(Tabs));
        OnPropertyChanged(nameof(CanGoBack));
    }

    public void SelectTab(MobileTab tab)
    {
        if (!stacks.TryGetValue(tab, out var nextStack))
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "This tab has not been added to the shell yet.");
        if (globalOverlay is not null)
            return;
        if (currentTab == tab)
        {
            if (Current is ITabReselectHandler handler && handler.OnTabReselected())
                return;
            PopToRoot(nextStack);
            return;
        }
        currentTab = tab;
        OnPropertyChanged(nameof(CurrentTab));
        Current = nextStack[^1];
        OnPropertyChanged(nameof(CanGoBack));
    }

    public void ReplaceTabRoot(MobileTab tab, object root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (!stacks.TryGetValue(tab, out var tabStack))
            throw new ArgumentOutOfRangeException(nameof(tab));
        foreach (var page in tabStack.Skip(1).Reverse())
            (page as INavigationLeaving)?.OnLeaving();
        tabStack.Clear();
        tabStack.Add(root);
        if (globalOverlay is null && currentTab == tab)
            Current = root;
        OnPropertyChanged(nameof(CanGoBack));
    }

    public bool GoBack()
    {
        if (backHandlers.Count > 0 && backHandlers[^1].HandleBack())
            return true;
        if (globalOverlay is not null)
        {
            var leavingOverlay = globalOverlay;
            globalOverlay = null;
            Current = CurrentStack[^1];
            OnPropertyChanged(nameof(HasOverlay));
            (leavingOverlay as INavigationLeaving)?.OnLeaving();
            OnPropertyChanged(nameof(CanGoBack));
            return true;
        }
        if (Current is IBackHandler page && page.HandleBack())
            return true;
        if (CurrentStack.Count <= 1)
            return false;
        var leaving = CurrentStack[^1];
        CurrentStack.RemoveAt(CurrentStack.Count - 1);
        Current = CurrentStack[^1];
        (leaving as INavigationLeaving)?.OnLeaving();
        OnPropertyChanged(nameof(CanGoBack));
        return true;
    }

    public IDisposable RegisterBackHandler(IBackHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        backHandlers.Add(handler);
        OnPropertyChanged(nameof(CanGoBack));
        return new Detach(() =>
        {
            backHandlers.Remove(handler);
            OnPropertyChanged(nameof(CanGoBack));
        });
    }

    public IDisposable AttachBackButton(TopLevel topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        EventHandler<RoutedEventArgs> handler = (_, e) =>
        {
            if (e.Handled)
                return;
            if (GoBack())
                e.Handled = true;
        };
        topLevel.BackRequested += handler;
        return new Detach(() => topLevel.BackRequested -= handler);
    }

    private List<object> CurrentStack => stacks[currentTab];

    private void PopToRoot(List<object> tabStack)
    {
        while (tabStack.Count > 1)
        {
            var leaving = tabStack[^1];
            tabStack.RemoveAt(tabStack.Count - 1);
            (leaving as INavigationLeaving)?.OnLeaving();
        }
        if (globalOverlay is null)
            Current = tabStack[^1];
        OnPropertyChanged(nameof(CanGoBack));
    }

    private sealed class Detach(Action action) : IDisposable
    {
        private Action? action = action;

        public void Dispose()
        {
            action?.Invoke();
            action = null;
        }
    }
}
