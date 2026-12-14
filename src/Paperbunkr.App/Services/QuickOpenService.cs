using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public class QuickOpenService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public QuickOpenService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal QuickOpenService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public static readonly IReadOnlyList<(string Key, string Label)> Screens = new[]
    {
        ("home", "Home"),
        ("insights", "Insights"),
        ("library", "Library"),
        ("books", "Books"),
        ("smart", "Smart Lists"),
        ("reading", "Reading Lists"),
        ("events", "Continuity"),
        ("cast", "The cast"),
        ("wanted", "Wanted (comic acquisition)"),
        ("preferences", "Preferences"),
    };

    public static readonly IReadOnlyList<(string Key, string Label, string Icon)> Actions = new[]
    {
        ("addFolder", "Add folder…", "FolderOpen"),
        ("customizeHome", "Customise Home", "Options"),
        ("refreshHome", "Refresh Home", "ArrowClockwise"),
        ("addIssue", "Add issue to library…", "Add"),
        ("newReadingList", "New reading list…", "Add"),
        ("importCe", "Import from ComicRack…", "ArrowDownload"),
        ("surprise", "Surprise me with something unread", "ArrowShuffle"),
        ("continueReading", "Continue reading", "Play"),
        ("showUnread", "Show unread only", "Filter"),
        ("showReading", "Show what I am reading", "Filter"),
        ("newsprint", "Switch ink or newsprint theme", "Color"),
        ("toggleStage", "Hide or show the stage", "PanelTopExpand"),
        ("coverSize", "Bigger or smaller covers", "Grid"),
        ("manageCollections", "Manage collections…", "Collections"),
        ("importFiles", "Import files or reading lists…", "ArrowDownload"),
        ("newSmartList", "New smart list…", "Add"),
        ("allSmartLists", "Show all smart lists", "Grid"),
        ("newEvent", "New event…", "Add"),
        ("newContinuity", "New continuity…", "Add"),
        ("allEvents", "Show all events", "Grid"),
        ("reviewEvents", "Review event suggestions", "MailInbox"),
        ("surpriseEvent", "Surprise me with an event", "ArrowShuffle"),
        ("smartEditRules", "Edit the smart list's rules", "Options"),
        ("smartDuplicate", "Duplicate the smart list", "Copy"),
        ("smartSurprise", "Surprise me from the smart list", "ArrowShuffle"),
        ("importSmartList", "Import a ComicRack smart list…", "ArrowDownload"),
        ("addGoal", "Add a reading goal…", "Add"),
        ("insightsTrends", "Show reading trends", "DataHistogram"),
        ("insightsHistory", "Show reading history", "History"),
        ("insightsRecap", "Show the year in review", "Star"),
    };

    public IReadOnlyList<QuickOpenEntry> BuildIndex()
    {
        using var context = _contextFactory();

        var series = context.Series.AsNoTracking()
            .Select(s => new { s.Id, s.Name, s.CoverIssueId })
            .ToList();

        var coverFiles = context.Issues.AsNoTracking()
            .Select(i => new { i.Id, i.SeriesId, i.FilePath, i.FileSize, i.LastPageRead })
            .ToList()
            .GroupBy(i => i.SeriesId)
            .ToDictionary(g => g.Key, g => g.OrderBy(i => i.Id).ToList());

        var altTitles = context.SeriesTitles.AsNoTracking()
            .Select(t => new { t.SeriesId, t.Value })
            .ToList()
            .GroupBy(t => t.SeriesId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Value).ToList());

        var issues = context.Issues.AsNoTracking()
            .Select(i => new { i.Id, i.Number, i.Title, SeriesName = i.Series!.Name, i.OpenedTime })
            .ToList();

        var books = context.Books.AsNoTracking()
            .Select(b => new { b.Id, b.Title, b.Author, b.LastOpenedTime })
            .ToList();

        var readingLists = context.ReadingLists.AsNoTracking().Select(x => new { x.Id, x.Name }).ToList();
        var smartLists = context.SmartLists.AsNoTracking().Select(x => new { x.Id, x.Name }).ToList();
        var collections = context.Collections.AsNoTracking().Select(x => new { x.Id, x.Name }).ToList();
        var storyEvents = context.StoryEvents.AsNoTracking().Select(x => new { x.Id, x.Name }).ToList();
        var continuities = context.Continuities.AsNoTracking().Select(x => new { x.Id, x.Name }).ToList();

        var entries = new List<QuickOpenEntry>(
            series.Count + issues.Count + books.Count + readingLists.Count + smartLists.Count +
            collections.Count + storyEvents.Count + continuities.Count + Screens.Count + Actions.Count);

        foreach (var s in series)
        {
            string primary = s.Name;
            if (altTitles.TryGetValue(s.Id, out var alts))
            {
                foreach (var a in alts.Where(a => !string.Equals(a, s.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    primary += "  " + a;
                }
            }

            string? progress = coverFiles.TryGetValue(s.Id, out var counted)
                ? $"{counted.Count(f => f.LastPageRead is > 0)} of {counted.Count} read"
                : null;

            entries.Add(new QuickOpenEntry(QuickOpenKind.Series, s.Id, primary, progress, "BookOpen", null)
            {
                CoverKey = coverFiles.TryGetValue(s.Id, out var files)
                    && (files.FirstOrDefault(f => f.Id == s.CoverIssueId) ?? files.FirstOrDefault()) is { } cover
                        ? CoverFingerprint.Stem(cover.Id, cover.FilePath, cover.FileSize)
                        : null,
            });
        }

        foreach (var i in issues)
        {
            string primary = IssueTitle(i.SeriesName, i.Number, i.Title);
            entries.Add(new QuickOpenEntry(QuickOpenKind.Issue, i.Id, primary, i.SeriesName, "Book", i.OpenedTime));
        }

        foreach (var b in books)
        {
            entries.Add(new QuickOpenEntry(QuickOpenKind.Book, b.Id, b.Title, b.Author, "Book", b.LastOpenedTime));
        }

        foreach (var x in readingLists)
            entries.Add(new QuickOpenEntry(QuickOpenKind.ReadingList, x.Id, x.Name, null, "List", null));
        foreach (var x in smartLists)
            entries.Add(new QuickOpenEntry(QuickOpenKind.SmartList, x.Id, x.Name, null, "Sparkle", null));
        foreach (var x in collections)
            entries.Add(new QuickOpenEntry(QuickOpenKind.Collection, x.Id, x.Name, null, "Apps", null));
        foreach (var x in storyEvents)
            entries.Add(new QuickOpenEntry(QuickOpenKind.StoryEvent, x.Id, x.Name, null, "Star", null));
        foreach (var x in continuities)
            entries.Add(new QuickOpenEntry(QuickOpenKind.Continuity, x.Id, x.Name, null, "Layer", null));

        foreach (var x in context.Characters.AsNoTracking().Select(e => new { e.Id, e.Name }).ToList())
            entries.Add(new QuickOpenEntry(QuickOpenKind.CastMember, x.Id, x.Name, "Character", "People", null, nameof(Paperbunkr.Data.Entities.ComicMetadataEntityKind.Character)));
        foreach (var x in context.Teams.AsNoTracking().Select(e => new { e.Id, e.Name }).ToList())
            entries.Add(new QuickOpenEntry(QuickOpenKind.CastMember, x.Id, x.Name, "Team", "People", null, nameof(Paperbunkr.Data.Entities.ComicMetadataEntityKind.Team)));
        foreach (var x in context.Creators.AsNoTracking().Select(e => new { e.Id, e.Name }).ToList())
            entries.Add(new QuickOpenEntry(QuickOpenKind.CastMember, x.Id, x.Name, "Creator", "People", null, nameof(Paperbunkr.Data.Entities.ComicMetadataEntityKind.Creator)));
        foreach (var x in context.Locations.AsNoTracking().Select(e => new { e.Id, e.Name }).ToList())
            entries.Add(new QuickOpenEntry(QuickOpenKind.CastMember, x.Id, x.Name, "Location", "People", null, nameof(Paperbunkr.Data.Entities.ComicMetadataEntityKind.Location)));

        foreach (var (key, label) in Screens)
            entries.Add(new QuickOpenEntry(QuickOpenKind.Screen, null, label, null, ScreenIcon(key), null, key));
        foreach (var (key, label, icon) in Actions)
            entries.Add(new QuickOpenEntry(QuickOpenKind.Action, null, label, null, icon, null, key));

        return entries;
    }

    private static string ScreenIcon(string key) => key switch
    {
        "home" => "Home",
        "insights" => "DataHistogram",
        "library" => "Library",
        "books" => "Book",
        "smart" => "Sparkle",
        "reading" => "List",
        "events" => "Layer",
        "cast" => "People",
        "wanted" => "Bookmark",
        "preferences" => "Settings",
        _ => "Home",
    };

    private static string IssueTitle(string seriesName, string? number, string? title)
    {
        string head = string.IsNullOrWhiteSpace(number) ? seriesName : $"{seriesName} #{number}";
        return string.IsNullOrWhiteSpace(title) ? head : $"{head} – {title}";
    }
}
