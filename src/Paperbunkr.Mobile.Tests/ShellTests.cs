using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Paperbunkr.Mobile.Services;
using Paperbunkr.Mobile.ViewModels;
using Paperbunkr.Mobile.Views;

namespace Paperbunkr.Mobile.Tests;

public class NavigationServiceTests
{
    [Fact]
    public void Navigate_and_go_back_walk_the_stack()
    {
        var root = new object();
        var page = new object();
        var nav = new NavigationService(root);
        var changes = new List<string?>();
        nav.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Assert.Same(root, nav.Current);
        Assert.False(nav.CanGoBack);
        Assert.False(nav.GoBack());

        nav.NavigateTo(page);
        Assert.Same(page, nav.Current);
        Assert.True(nav.CanGoBack);

        Assert.True(nav.GoBack());
        Assert.Same(root, nav.Current);
        Assert.False(nav.CanGoBack);
        Assert.Contains(nameof(INavigationService.Current), changes);
        Assert.Contains(nameof(INavigationService.CanGoBack), changes);
    }
}

public class ShellHeadlessTests
{
    private static RoutedEventArgs RaiseBack(TopLevel topLevel)
    {
        var args = new RoutedEventArgs(TopLevel.BackRequestedEvent);
        topLevel.RaiseEvent(args);
        return args;
    }

    [Fact]
    public Task Back_button_pops_a_page_and_is_left_unhandled_at_the_root() => HeadlessSession.RunAsync(() =>
    {
        var root = new LibraryPlaceholderViewModel();
        var nav = new NavigationService(root);
        var window = new Window { Content = new MainView { DataContext = new MainViewModel(nav) } };
        window.Show();
        try
        {
            nav.NavigateTo(new object());
            var first = RaiseBack(window);
            Assert.True(first.Handled);
            Assert.Same(root, nav.Current);

            var second = RaiseBack(window);
            Assert.False(second.Handled); // root: Android does its default (leave the app)
            Assert.Same(root, nav.Current);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Back_handler_detaches_with_the_view() => HeadlessSession.RunAsync(() =>
    {
        var nav = new NavigationService(new LibraryPlaceholderViewModel());
        var view = new MainView { DataContext = new MainViewModel(nav) };
        var window = new Window { Content = view };
        window.Show();
        nav.NavigateTo(new object());
        window.Content = null; // view detached: its back subscription must go with it

        var args = RaiseBack(window);
        Assert.False(args.Handled);
        Assert.True(nav.CanGoBack);
        window.Close();
    });

    [Fact]
    public Task Main_view_loads_with_tokens_and_shows_the_empty_library() => HeadlessSession.RunAsync(() =>
    {
        var view = new MainView { DataContext = new MainViewModel(new NavigationService(new LibraryPlaceholderViewModel())) };
        var window = new Window { Content = view, Width = 412, Height = 915 }; // a typical phone in dp
        window.Show();
        try
        {
            var texts = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("Library", texts); // the tab's header title
            Assert.Contains("Your library is empty", texts);

            // Token-driven: the background is the PbSurface1 token, not a default.
            Assert.True(view.TryFindResource("PbSurface1Brush", view.ActualThemeVariant, out var surface));
            Assert.Equal(((ISolidColorBrush)surface!).Color, ((ISolidColorBrush)view.Background!).Color);

            // The type class applied: the header title is pbTextHeading, the desktop's 22 px.
            var title = view.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Library");
            Assert.Equal(22, title.FontSize);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Touch_target_token_is_48dp_and_icon_buttons_honour_it() => HeadlessSession.RunAsync(() =>
    {
        Assert.True(Application.Current!.TryGetResource("PbTouchTarget", null, out var size));
        Assert.Equal(48d, size);

        var button = new Button { Classes = { "iconButton" }, Content = new Border { Width = 16, Height = 16 } };
        var window = new Window { Content = new StackPanel { Children = { button } } };
        window.Show();
        try
        {
            Assert.True(button.Bounds.Width >= 48 && button.Bounds.Height >= 48, $"icon button is {button.Bounds.Size}");
        }
        finally
        {
            window.Close();
        }
    });
}

/// <summary>Plan step 1.5: per-tab stacks, re-tap, the back order, the modal layer and the tab bar's visibility.</summary>
public class TabShellTests
{
    private sealed class Page(string name) : ITabReselectHandler, IBackHandler, INavigationLeaving
    {
        public string Name { get; } = name;
        public bool AtTop { get; set; } = true;
        public bool HasSearch { get; set; }
        public int Left { get; private set; }

        public bool OnTabReselected()
        {
            if (AtTop)
                return false;
            AtTop = true; // scrolled to the top
            return true;
        }

        public bool HandleBack()
        {
            if (!HasSearch)
                return false;
            HasSearch = false;
            return true;
        }

        public void OnLeaving() => Left++;

        public override string ToString() => Name;
    }

    private sealed class Reader : IGlobalNavigationOverlay
    {
        public int Left { get; private set; }

        public void OnLeaving() => Left++;
    }

    private sealed class Sheet : IBackHandler
    {
        public bool Open { get; set; } = true;

        public bool HandleBack()
        {
            if (!Open)
                return false;
            Open = false;
            return true;
        }
    }

    [Fact]
    public void Switching_tabs_keeps_each_tabs_stack()
    {
        var library = new Page("library");
        var home = new Page("home");
        var series = new Page("series");
        var nav = new NavigationService(library);
        nav.AddTab(MobileTab.Home, home);

        nav.NavigateTo(series);                 // Library: library > series
        nav.SelectTab(MobileTab.Home);
        Assert.Same(home, nav.Current);
        nav.SelectTab(MobileTab.Library);
        Assert.Same(series, nav.Current);       // still on the series page
        Assert.Equal(0, series.Left);
        Assert.True(nav.GoBack());
        Assert.Same(library, nav.Current);
        Assert.Equal(1, series.Left);
    }

    [Fact]
    public void Retapping_the_current_tab_scrolls_to_the_top_then_returns_to_its_main_screen()
    {
        var library = new Page("library");
        var series = new Page("series") { AtTop = false };
        var nav = new NavigationService(library);
        nav.NavigateTo(series);

        nav.SelectTab(MobileTab.Library);       // first tap: scroll to the top
        Assert.Same(series, nav.Current);
        Assert.True(series.AtTop);

        nav.SelectTab(MobileTab.Library);       // at the top: back to the tab's main screen
        Assert.Same(library, nav.Current);
        Assert.Equal(1, series.Left);
    }

    [Fact]
    public void Back_goes_sheet_then_reader_then_search_then_stack_then_leaves_the_app()
    {
        var library = new Page("library");
        var series = new Page("series") { HasSearch = true };
        var nav = new NavigationService(library);
        nav.NavigateTo(series);
        var reader = new Reader();
        nav.NavigateTo(reader);
        var sheet = new Sheet();
        var registration = nav.RegisterBackHandler(sheet);

        Assert.True(nav.GoBack());              // 1: the open sheet
        Assert.False(sheet.Open);
        Assert.Same(reader, nav.Current);
        registration.Dispose();

        Assert.True(nav.GoBack());              // 2: the reader
        Assert.Same(series, nav.Current);
        Assert.Equal(1, reader.Left);

        Assert.True(nav.GoBack());              // 3: the page's active search
        Assert.False(series.HasSearch);
        Assert.Same(series, nav.Current);

        Assert.True(nav.GoBack());              // 4: the tab's stack
        Assert.Same(library, nav.Current);

        Assert.False(nav.GoBack());             // 5: root, unhandled: Android leaves the app
    }

    [Fact]
    public void A_reader_opened_over_a_reader_leaves_the_first_one()
    {
        var nav = new NavigationService(new Page("library"));
        var first = new Reader();
        var second = new Reader();
        nav.NavigateTo(first);

        nav.NavigateTo(second);                 // slice 3's "Next issue"

        Assert.Equal(1, first.Left);            // progress flushed, archive and bitmaps released
        Assert.Same(second, nav.Current);
        Assert.True(nav.GoBack());
        Assert.Equal(1, second.Left);
        Assert.Equal(1, first.Left);
    }

    [Fact]
    public void The_tab_bar_hides_with_one_tab_in_the_reader_and_on_Welcome()
    {
        var library = new Page("library");
        var nav = new NavigationService(library);
        var shell = new MainViewModel(nav);
        Assert.False(shell.ShowTabBar);         // slice 1: Library only

        nav.AddTab(MobileTab.Home, new Page("home"));
        Assert.True(shell.ShowTabBar);
        Assert.Equal(new[] { MobileTab.Library, MobileTab.Home }, shell.TabItems.Select(t => t.Tab));
        Assert.True(shell.TabItems[0].IsSelected);

        nav.NavigateTo(new Reader());
        Assert.False(shell.ShowTabBar);
        Assert.False(shell.ShowAppHeader);
        nav.GoBack();
        Assert.True(shell.ShowTabBar);

        nav.SelectTab(MobileTab.Home);
        Assert.True(shell.TabItems[1].IsSelected);
        Assert.False(shell.TabItems[0].IsSelected);
        Assert.Equal("Home", shell.HeaderTitle);
    }

    [Fact]
    public void Settings_opens_on_the_current_tab_and_back_returns_from_it()
    {
        var library = new Page("library");
        var nav = new NavigationService(library);
        var settings = new object();
        var shell = new MainViewModel(nav, () => settings);

        shell.OpenSettingsCommand.Execute(null);
        Assert.Same(settings, nav.Current);
        Assert.True(nav.GoBack());
        Assert.Same(library, nav.Current);
    }

    [Fact]
    public Task Welcome_hides_the_tab_bar_and_header_and_the_back_button_leaves_from_it() => HeadlessSession.RunAsync(() =>
    {
        using var storage = new FakePlatformStorage();
        var library = storage.OpenLibrary();
        var welcome = new WelcomeViewModel(storage, library, new LibraryViewModel(library, storage));
        var nav = new NavigationService(welcome);
        nav.AddTab(MobileTab.Home, new Page("home"));
        var shell = new MainViewModel(nav);
        Assert.False(shell.ShowTabBar);
        Assert.False(shell.ShowAppHeader);
        Assert.False(nav.GoBack());
    });
}
