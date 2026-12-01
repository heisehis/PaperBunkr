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

/// <summary>
/// The shell's navigation (design §3, plan step 1.5), and the ONE place the Android back button is handled (plan §0 input rule:
/// no per-screen key handlers). Pages are view models; views are chosen by data templates.
/// <list type="bullet">
/// <item>Each tab keeps its own stack; switching tabs keeps them.</item>
/// <item>The modal layer sits above every tab: the reader (<see cref="IGlobalNavigationOverlay"/>) and the open sheets and confirm
/// cards (<see cref="RegisterBackHandler"/>).</item>
/// <item>Back order: the top open sheet/confirm card → the reader → the current page's own claim (an active search or selection,
/// <see cref="IBackHandler"/> on the page) → the tab's stack → unhandled, so Android leaves the app.</item>
/// <item>Re-tapping the current tab: the page may scroll to its top (<see cref="ITabReselectHandler"/>); when it doesn't (it is
/// already at the top), the tab pops to its main screen.</item>
/// </list>
/// </summary>
public interface INavigationService : INotifyPropertyChanged
{
    /// <summary>The page on top of the stack.</summary>
    object Current { get; }

    MobileTab CurrentTab { get; }

    ReadOnlyObservableCollection<MobileTab> Tabs { get; }

    bool CanGoBack { get; }

    /// <summary>True while the reader (an <see cref="IGlobalNavigationOverlay"/>) is above the tabs.</summary>
    bool HasOverlay { get; }

    void NavigateTo(object page);

    void AddTab(MobileTab tab, object root);

    void SelectTab(MobileTab tab);

    void ReplaceTabRoot(MobileTab tab, object root);

    /// <summary>Pops one page. Returns false at the root (nothing to go back to).</summary>
    bool GoBack();

    /// <summary>Registers the top modal surface as the first back target. Dispose when it closes.</summary>
    IDisposable RegisterBackHandler(IBackHandler handler);

    /// <summary>Routes <see cref="TopLevel.BackRequested"/> (Android back button / back gesture) to <see cref="GoBack"/>. At the
    /// root the request is left unhandled, so Android does its default (leave the app). Dispose to detach.</summary>
    IDisposable AttachBackButton(TopLevel topLevel);
}

/// <summary>Something that can claim Android back before the page stack: an open sheet or confirm card (registered), or the
/// current page itself while it has an active search or selection to clear.</summary>
public interface IBackHandler
{
    /// <returns>True when it consumed the back press.</returns>
    bool HandleBack();
}

/// <summary>A data context that exposes the shell's navigation (the shell's view model), so controls can find it.</summary>
public interface INavigationHost
{
    INavigationService Navigation { get; }
}

/// <summary>A page that must clean up when it is popped (the reader: save progress, release bitmaps, close the archive).</summary>
public interface INavigationLeaving
{
    void OnLeaving();
}

/// <summary>A view model that is displayed above every tab, such as the reader.</summary>
public interface IGlobalNavigationOverlay : INavigationLeaving
{
}

public interface ITabReselectHandler
{
    /// <returns>True when the current page handled the re-tap, such as by scrolling to the top.</returns>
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

    /// <summary>True while the reader (or another overlay) is on top of the tabs: the shell hides its tab bar.</summary>
    public bool HasOverlay => globalOverlay is not null;

    public void NavigateTo(object page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page is IGlobalNavigationOverlay)
        {
            // A second overlay replaces the first (slice 3's "Next issue" opens a reader over a reader): the replaced one must
            // still flush its progress and release its archive and bitmaps.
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
            // First tap scrolls the page to its top (when it can); a tap at the top returns to the tab's main screen.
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
