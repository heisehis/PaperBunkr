using CommunityToolkit.Mvvm.ComponentModel;
using FluentIcons.Common;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels.Home;

public abstract class HomeSectionViewModel : ObservableObject
{
    protected HomeSectionViewModel(HomeScreenViewModel home, string key, Symbol icon, string headerAutomationId)
    {
        Home = home;
        Key = key;
        Icon = icon;
        HeaderAutomationId = headerAutomationId;
    }

    public HomeScreenViewModel Home { get; }

    public string Key { get; }

    public virtual string Title => HomeSectionKey.DisplayName(Key);

    public Symbol Icon { get; }

    public string HeaderAutomationId { get; }
}

public sealed class SpotlightSectionViewModel : HomeSectionViewModel
{
    public SpotlightSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.Spotlight, Symbol.Sparkle, "HomeSpotlightSectionHeader") { }
}

public sealed class NeedsAttentionSectionViewModel : HomeSectionViewModel
{
    public NeedsAttentionSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.NeedsAttention, Symbol.Flag, "HomeNeedsAttentionHeader") { }
}

public sealed class ContinueReadingSectionViewModel : HomeSectionViewModel
{
    public ContinueReadingSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.ContinueReading, Symbol.BookOpen, "HomeContinueReadingHeader") { }
}

public sealed class UpNextSectionViewModel : HomeSectionViewModel
{
    public UpNextSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.UpNext, Symbol.ArrowRight, "HomeUpNextHeader") { }
}

public sealed class PullListThisWeekSectionViewModel : HomeSectionViewModel
{
    public PullListThisWeekSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.PullListThisWeek, Symbol.Calendar, "HomePullListThisWeekHeader") { }
}

public sealed class RecentlyAddedSectionViewModel : HomeSectionViewModel
{
    public RecentlyAddedSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.RecentlyAdded, Symbol.New, "HomeRecentlyAddedHeader") { }
}

public sealed class BookUpNextSectionViewModel : HomeSectionViewModel
{
    public BookUpNextSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.BookUpNext, Symbol.ArrowRight, "HomeBookUpNextHeader") { }
}

public sealed class BookRecentlyAddedSectionViewModel : HomeSectionViewModel
{
    public BookRecentlyAddedSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.BookRecentlyAdded, Symbol.New, "HomeBookRecentlyAddedHeader") { }
}

public sealed class CollectionsSectionViewModel : HomeSectionViewModel
{
    public CollectionsSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.Collections, Symbol.Collections, "HomeCollectionsHeader") { }
}

public sealed class BecauseYouReadSectionViewModel : HomeSectionViewModel
{
    public BecauseYouReadSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.BecauseYouRead, Symbol.Lightbulb, "HomeBecauseYouReadHeader") { }
}

public sealed class ReadingListSectionViewModel : HomeSectionViewModel
{
    public ReadingListSectionViewModel(HomeScreenViewModel home)
        : base(home, HomeSectionKey.ReadingList, Symbol.TextBulletList, "HomeReadingListSpotlightHeader") { }
}
