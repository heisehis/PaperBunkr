using System.Collections.Generic;
using System.Linq;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels.Home;

public sealed class HomeContextMenuProvider : IContextMenuProvider, IContextMenuHeadingProvider
{
    private readonly HomeScreenViewModel _home;

    public HomeContextMenuProvider(HomeScreenViewModel home) => _home = home;

    public IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target) => target switch
    {
        LongboxPickViewModel pick => Compact(
            ContextMenuEntry.Item("Read now", _home.ReadPickCommand, pick, Symbol.Play, inputGesture: "Enter"),
            ContextMenuEntry.Item("Open details", _home.OpenPickDetailsCommand, pick, Symbol.Info, inputGesture: "D"),
            ContextMenuEntry.Item("Show in Library", _home.ShowInLibraryCommand, pick.Sample.SeriesName, Symbol.Library),
            ContextMenuEntry.Separator,
            ContextMenuEntry.Item("Not today", _home.SkipPickCommand, pick, Symbol.Next, inputGesture: "S"),
            ContextMenuEntry.Item("Not interested in this series", _home.NotInterestedPickCommand, pick, Symbol.EyeOff)),
        HomeArrivalTile tile => Compact(
            ContextMenuEntry.Item("Read", _home.ReadArrivalCommand, tile, Symbol.Play, inputGesture: "Enter"),
            ContextMenuEntry.Item(tile.IsBook ? "Open book" : "Open series", _home.OpenArrivalCommand, tile, Symbol.Info),
            tile.IsBook ? null : ContextMenuEntry.Item("Show in Library", _home.ShowInLibraryCommand, tile.Title, Symbol.Library)),
        SeriesCardSample series => Compact(
            ContextMenuEntry.Item("Open series", _home.OpenSeriesCommand, series, Symbol.Info, inputGesture: "Enter"),
            ContextMenuEntry.Item("Show in Library", _home.ShowInLibraryCommand, series.Name, Symbol.Library),
            ContextMenuEntry.Separator,
            ContextMenuEntry.Item("Not interested", _home.NotInterestedCommand, series, Symbol.EyeOff)),
        HomeResumeCard card when card.Book is not null => Compact(
            ContextMenuEntry.Item("Read", _home.ReadBookRowCommand, card, Symbol.Play),
            ContextMenuEntry.Item("Open book", _home.OpenBookRowCommand, card, Symbol.Info, inputGesture: "Enter")),
        HomeResumeCard card => Compact(
            ContextMenuEntry.Item("Resume", _home.OpenResumeCommand, card, Symbol.Play, inputGesture: "Enter"),
            ContextMenuEntry.Item("Open series", _home.OpenSeriesCommand, card.Comic?.Series, Symbol.Info),
            ContextMenuEntry.Item("Show in Library", _home.ShowInLibraryCommand, card.Title, Symbol.Library)),
        HomeUpNextRow row => Compact(
            ContextMenuEntry.Item("Read", _home.OpenUpNextCommand, row, Symbol.Play, inputGesture: "Enter"),
            ContextMenuEntry.Item("Show in Library", _home.ShowInLibraryCommand, row.Item.SeriesName, Symbol.Library)),
        HomePullListCard => Compact(
            ContextMenuEntry.Item("Open in Wanted", _home.OpenPullListThisWeekCommand, null, Symbol.Bookmark, inputGesture: "Enter")),
        HomeCollectionCard collection => Compact(
            collection.HasContinue ? ContextMenuEntry.Item("Continue", _home.ContinueCollectionCommand, collection, Symbol.Play) : null,
            ContextMenuEntry.Item("Open in Library", _home.OpenCollectionCommand, collection, Symbol.Library, inputGesture: "Enter")),
        _ => null,
    };

    public ContextMenuHeading? BuildContextMenuHeading(object? target) => target switch
    {
        LongboxPickViewModel pick => new ContextMenuHeading(pick.Sample.CoverImage, pick.Sample.SeriesName, pick.Sample.NumberLabel),
        HomeArrivalTile tile => new ContextMenuHeading(tile.CoverImage, tile.Title, tile.IsBook ? "Book" : tile.MetaText),
        SeriesCardSample series => new ContextMenuHeading(series.CoverKey is string key ? Services.CoverImageCache.Get(key) : null, series.Name, "Series"),
        HomeResumeCard card => new ContextMenuHeading(card.CoverImage, card.Title, card.IsBook ? "Book" : "Series"),
        HomeUpNextRow row => new ContextMenuHeading(row.CoverImage, row.Item.SeriesName, row.Item.IssueLabel),
        HomePullListCard card => new ContextMenuHeading(card.Cover.Image, card.Title, "On your pull list"),
        HomeCollectionCard collection => new ContextMenuHeading(collection.CoverImage, collection.Name, "Collection"),
        _ => null,
    };

    private static IReadOnlyList<ContextMenuEntry> Compact(params ContextMenuEntry?[] entries) => ContextMenuEntry.Compact(entries);
}
