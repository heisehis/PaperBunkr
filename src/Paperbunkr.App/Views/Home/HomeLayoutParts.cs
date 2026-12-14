using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Theming.Layout;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.ViewModels.Home;

namespace Paperbunkr.App.Views.Home;

public static class HomeLayoutContract
{
    public const string Masthead = "Home.Masthead";
    public const string Search = "Home.Search";
    public const string Greeting = "Home.Greeting";
    public const string Sections = "Home.Sections";
    public const string Section = "Home.Section";

    public static ThemeLayoutContract Instance { get; } = new()
    {
        Screen = "Home",
        Version = 1,
        Slots = new[]
        {
            new ThemeLayoutSlot(Masthead, "The whole header row: greeting, counts, refresh, customise, search and help."),
            new ThemeLayoutSlot(Search, "The library search box and its button, on their own."),
            new ThemeLayoutSlot(Greeting, "The time-of-day greeting, on its own."),
            new ThemeLayoutSlot(Sections, "Every section the user has switched on, in the user's order."),
            new ThemeLayoutSlot(Section, "One section by key. Shows nothing while the user has that section hidden.", KeyProperty: "section", AllowedKeys: HomeSectionKey.Default),
        },
        Bindings = new Dictionary<string, string>
        {
            ["home.greeting"] = "The time-of-day greeting (text).",
            ["home.hasSections"] = "True while at least one section is switched on.",
            ["home.sectionCount"] = "How many sections are showing (number).",
            ["app.name"] = "The app's name (text).",
        },
        Commands = new Dictionary<string, string>
        {
            ["home.refresh"] = "Refresh the library.",
            ["home.search"] = "Search the library for what is typed in the search box.",
            ["home.openLibrary"] = "Open the Library.",
            ["home.openInsights"] = "Open Insights.",
            ["home.customize"] = "Open Preferences at the Home section settings.",
        },

        RequiredAnyOf = new IReadOnlyList<string>[]
        {
            new[] { Masthead, Search },
            new[] { Sections, Section },
        },
    };

    public static object? GetBinding(HomeScreenViewModel? vm, string name) => name switch
    {
        "home.greeting" => vm?.Greeting ?? string.Empty,
        "home.hasSections" => vm is { AllSectionsHidden: false },
        "home.sectionCount" => vm?.Sections.Count ?? 0,
        "app.name" => "Paperbunkr",
        _ => null,
    };

    public static ICommand? GetCommand(HomeScreenViewModel? vm, string name) => name switch
    {
        "home.refresh" => vm?.RefreshCommand,
        "home.search" => vm?.SearchCommand,
        "home.openLibrary" => vm?.GoToLibraryCommand,
        "home.openInsights" => vm?.OpenInsightsCommand,
        "home.customize" => vm?.OpenHomePreferencesCommand,
        _ => null,
    };

    public static Control? CreateSlot(ThemeLayoutNode node) => node.Type switch
    {
        Masthead => new HomeHeader(),
        Sections => new HomeSections(),
        Section => new HomeSectionSlot { SectionKey = node.Text("section") ?? string.Empty },
        Search => CreateSearch(),
        Greeting => CreateGreeting(),
        _ => null,
    };

    private static Control CreateSearch()
    {
        var box = new TextBox { PlaceholderText = "Search for a comic series...", FontSize = 12.5 };
        box.Classes.Add("searchBox");
        box.Bind(TextBox.TextProperty, new Binding(nameof(HomeScreenViewModel.SearchQuery)) { Mode = BindingMode.TwoWay });
        AutomationProperties.SetAutomationId(box, "HomeSearchBox");
        AutomationProperties.SetName(box, "Search the library");

        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && box.DataContext is HomeScreenViewModel { SearchCommand: { } search } && search.CanExecute(null))
            {
                search.Execute(null);
                e.Handled = true;
            }
        };

        var button = new Button { Content = "Search", Margin = new Thickness(8, 0, 0, 0) };
        button.Classes.Add("primary");
        button.Bind(Button.CommandProperty, new Binding(nameof(HomeScreenViewModel.SearchCommand)));
        AutomationProperties.SetAutomationId(button, "HomeSearchButton");

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(button, 1);
        grid.Children.Add(box);
        grid.Children.Add(button);
        return grid;
    }

    private static Control CreateGreeting()
    {
        var greeting = new TextBlock { HorizontalAlignment = HorizontalAlignment.Left };
        greeting.Classes.Add("pbTextHero");
        greeting.Bind(TextBlock.TextProperty, new Binding(nameof(HomeScreenViewModel.Greeting)));
        AutomationProperties.SetAutomationId(greeting, "HomeGreeting");
        return greeting;
    }
}

public sealed class HomeSectionSlot : ContentControl
{
    public static readonly StyledProperty<string> SectionKeyProperty = AvaloniaProperty.Register<HomeSectionSlot, string>(nameof(SectionKey), string.Empty);

    private HomeScreenViewModel? _viewModel;
    private HomeSections? _templates;

    public HomeSectionSlot()
    {
        ClipToBounds = false;
        ContentTemplate = new HomeSectionTemplateSelector(Lookup);
        DataContextChanged += (_, _) => Attach(DataContext as HomeScreenViewModel);
    }

    public string SectionKey
    {
        get => GetValue(SectionKeyProperty);
        set => SetValue(SectionKeyProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(ContentControl);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SectionKeyProperty)
        {
            Update();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Attach(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach(DataContext as HomeScreenViewModel);
    }

    private IDataTemplate? Lookup(string resourceKey) => (_templates ??= new HomeSections()).Lookup(resourceKey);

    private void Attach(HomeScreenViewModel? vm)
    {
        if (ReferenceEquals(vm, _viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            ((INotifyCollectionChanged)_viewModel.Sections).CollectionChanged -= OnSectionsChanged;
        }

        _viewModel = vm;
        if (_viewModel is not null)
        {
            ((INotifyCollectionChanged)_viewModel.Sections).CollectionChanged += OnSectionsChanged;
        }

        Update();
    }

    private void OnSectionsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    private void Update()
    {
        HomeSectionViewModel? section = _viewModel?.Sections.FirstOrDefault(s => string.Equals(s.Key, SectionKey, StringComparison.Ordinal));
        Content = section;
        IsVisible = section is not null;
    }
}
