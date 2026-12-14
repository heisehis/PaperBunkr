using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class MainViewModel
{
    private const string DetailActionPrefix = "detail.";

    private IReadOnlyList<QuickOpenEntry> ContextQuickOpenEntries() =>
        IsLibrary ? LibraryQuickOpenEntries() : DetailQuickOpenEntries();

    private IReadOnlyList<QuickOpenEntry> LibraryQuickOpenEntries()
    {
        var now = DateTime.UtcNow;
        var entries = new List<QuickOpenEntry>();
        void Command(string key, string label, string icon, string? shortcut = null) =>
            entries.Add(new QuickOpenEntry(QuickOpenKind.Action, null, label, null, icon, now, key) { Lead = true, Shortcut = shortcut });

        Command("continueReading", "Continue reading", "Play");
        Command("showUnread", "Show unread only", "Filter");
        Command("showReading", "Show what I am reading", "Filter");
        Command("newsprint", "Switch ink or newsprint theme", "Color", "T");
        Command("toggleStage", "Hide or show the stage", "PanelTopExpand", "S");
        Command("coverSize", "Bigger or smaller covers", "Grid", "D");
        Command("surprise", "Surprise me with something unread", "ArrowShuffle", "G");
        Command("addFolder", "Add folder…", "FolderOpen");
        return entries;
    }

    private IReadOnlyList<QuickOpenEntry> DetailQuickOpenEntries()
    {
        var entries = new List<QuickOpenEntry>();
        if (!IsDetail && !IsMangaDetail)
        {
            return entries;
        }

        var now = DateTime.UtcNow;
        string series = IsDetail ? Detail.SeriesTitle : MangaDetail.SeriesTitle;

        void Command(string key, string label, string icon) =>
            entries.Add(new QuickOpenEntry(QuickOpenKind.Action, null, label, series, icon, now, DetailActionPrefix + key));

        Command("continue", "Continue reading", "Play");
        Command("markread", "Mark all read", "Checkmark");
        Command("edit", IsDetail ? "Edit the selected issues" : "Edit series", "Edit");
        Command("listoptions", "List options…", "Options");
        Command("related", "Show related series", "Link");
        Command("details", "Show details and tags", "Info");
        Command("sources", "Show metadata sources and trackers", "Globe");

        var issues = IsDetail
            ? Detail.Tabs.Issues.Concat(Detail.Tabs.Specials).Select(c => (c.Id, Label: c.FullTitle ?? c.Title))
            : MangaDetail.Chapters.Select(c => (c.Id, Label: string.IsNullOrWhiteSpace(c.Title) ? c.DisplayNumber : $"{c.DisplayNumber} {c.Title}"));
        entries.AddRange(issues.Select(i => new QuickOpenEntry(QuickOpenKind.Issue, i.Id, i.Label, series, "BookOpen", null)));
        return entries;
    }

    private bool RunDetailQuickOpenAction(string key)
    {
        if (!key.StartsWith(DetailActionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        bool comic = IsDetail;
        switch (key[DetailActionPrefix.Length..])
        {
            case "continue":
                (comic ? Detail.ContinueCommand : MangaDetail.ContinueCommand).Execute(null);
                break;
            case "markread" when comic && Detail.CurrentSeriesId is int comicId:
                Detail.MarkSeries(comicId, true);
                break;
            case "markread" when !comic && MangaDetail.CurrentSeriesId is int mangaId:
                MangaDetail.MarkSeries(mangaId, true);
                break;
            case "edit" when comic:
                if (Detail.EditCommand.CanExecute(null))
                {
                    Detail.EditCommand.Execute(null);
                }

                break;
            case "edit":
                MangaDetail.EditSeriesCommand.Execute(null);
                break;
            case "listoptions":
                (comic ? Detail.Tabs.ListLayouts : MangaDetail.ListLayouts)?.ShowListOptionsCommand.Execute(null);
                break;
            case "related":
                (comic ? Detail.Tabs.GoRelatedCommand : MangaDetail.GoRelatedTabCommand).Execute(null);
                break;
            case "details":
                (comic ? Detail.Tabs.GoDetailsCommand : MangaDetail.GoDetailsTabCommand).Execute(null);
                break;
            case "sources":
                (comic ? Detail.Tabs.GoSourcesCommand : MangaDetail.GoSourcesTabCommand).Execute(null);
                break;
        }

        return true;
    }
}
