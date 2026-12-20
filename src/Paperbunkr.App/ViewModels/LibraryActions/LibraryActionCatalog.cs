using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia.Input;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Input;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels.LibraryActions;

[Flags]
public enum LibraryActionTargets
{
    None = 0,
    Issue = 1,
    Series = 2,
    RemoteIssue = 4,
    RemoteSeries = 8,
    Local = Issue | Series,
}

public sealed record LibraryAction(string Id, LibraryActionTargets AppliesTo, Func<LibraryActionContext, ContextMenuEntry?> Build);

public sealed record LibraryBarItem(ContextMenuEntry? Entry, bool IsSeparator, bool IsTrailing, string? ActionId)
{
    public string ToolTip => Entry is null ? string.Empty
        : string.IsNullOrEmpty(Entry.InputGesture) ? Entry.Header ?? string.Empty : $"{Entry.Header} ({Entry.InputGesture})";

    public bool HasChildren => Entry?.Children is { Count: > 0 };

    public string Label => Entry?.Header ?? string.Empty;

    public bool ShowsLabel => ActionId is "edit" or "bar-mark-read" or "add-to" or "remove-collection" or "delete" or MoreId;

    public const string MoreId = "more";

    public bool IsPrimary => ActionId is "edit" or "bar-mark-read" or "add-to" or "remove-collection" or "delete" or "clear-selection";

    public string BarText => ActionId switch
    {
        "edit" => "Edit",
        "bar-mark-read" => "Mark read",
        "add-to" => "Add to",
        "remove-collection" => "Remove",
        "delete" => "Delete…",
        MoreId => "More",
        _ => Label,
    };

    public Symbol Icon => Entry?.Icon ?? Symbol.Circle;

    public bool IsEnabled => Entry?.IsEnabled ?? false;

    public bool IsDanger => Entry?.IsDanger ?? false;

    public string AutomationId => ActionId is null ? string.Empty : $"LibraryBarAction_{ActionId}";
}

public sealed class LibraryActionCatalog
{
    private const string Sep = "|";
    private const string Trail = ">";

    private static readonly string[] IssueMenuOrder =
    {
        "open", Sep,
        "edit", "rating", "mark", "add-list", "add-collection", "remove-collection", "show-in-list", Sep,
        "go-series", "series-setters", Sep,
        "scrape", "scrape-organize", "organize", Sep,
        "copy-data", "paste-data", "clear-data", "tidy", "write-files", "refresh", Sep,
        "reveal", "copy-paths", "compare", Sep,
        "plugins", Sep,
        "select-all", "invert", "clear-selection", Sep,
        "delete",
    };

    private static readonly string[] RemoteIssueMenuOrder =
    {
        "open", Sep, "mark", "go-series", "copy-data", Sep, "select-all", "invert", "clear-selection",
    };

    private static readonly string[] SeriesMenuOrder =
    {
        "open", "edit", "mark", "add-list", "add-collection", "remove-collection", Sep,
        "content-type", "reading-direction", "publication-status", "reading-status", "classify", "detail-layout", Sep,
        "scrape", "scrape-organize", "organize", "tidy", "write-files", "refresh", "merge", "restore-series-name", "allow-series-split", Sep,
        "reveal", "copy-paths", Sep,
        "plugins", Sep,
        "select-all", "invert", "clear-selection", Sep,
        "delete",
    };

    private static readonly string[] RemoteSeriesMenuOrder =
    {
        "open", Sep, "select-all", "invert", "clear-selection",
    };

    private static readonly string[] IssueBarOrder =
    {
        "edit", "rating", Sep,
        "bar-mark-read", "bar-mark-unread", "add-to", "remove-collection", Sep,
        "scrape", "organize", "write-files", "paste-data", "clear-data", "refresh", Sep,
        "reveal", "copy-paths", "plugins",
        Trail, "delete", "clear-selection",
    };

    private static readonly string[] SeriesBarOrder =
    {
        "edit", Sep,
        "bar-mark-read", "bar-mark-unread", "add-to", "remove-collection", Sep,
        "scrape", "organize", "write-files", "merge", "refresh", "classify", Sep,
        "reveal", "copy-paths", "plugins",
        Trail, "delete", "clear-selection",
    };

    public static readonly IReadOnlyDictionary<string, (string ActionId, string? Child)> KeyActions = new Dictionary<string, (string, string?)>
    {
        [InputActionIds.LibraryEdit] = ("edit", null),
        [InputActionIds.LibraryRate0] = ("rating", "None"),
        [InputActionIds.LibraryRate1] = ("rating", "1 Star"),
        [InputActionIds.LibraryRate2] = ("rating", "2 Stars"),
        [InputActionIds.LibraryRate3] = ("rating", "3 Stars"),
        [InputActionIds.LibraryRate4] = ("rating", "4 Stars"),
        [InputActionIds.LibraryRate5] = ("rating", "5 Stars"),
        [InputActionIds.LibraryMarkRead] = ("bar-mark-read", null),
        [InputActionIds.LibraryMarkUnread] = ("bar-mark-unread", null),
        [InputActionIds.LibraryReveal] = ("reveal", null),
        [InputActionIds.LibraryCopyData] = ("copy-data", null),
        [InputActionIds.LibraryPasteData] = ("paste-data", null),
        [InputActionIds.LibraryCopyPaths] = ("copy-paths", null),
    };

    private readonly LibraryScreenViewModel _vm;
    private readonly Dictionary<string, LibraryAction> _actions;

    private readonly IInputService _input;

    public LibraryActionCatalog(LibraryScreenViewModel vm, IInputService? input = null)
    {
        _vm = vm;
        _input = input ?? InputServiceLocator.Current;
        _actions = CreateActions().ToDictionary(a => a.Id);
    }

    private string? Hint(string inputActionId) => _input.ShortcutText(inputActionId);

    private string? RatingRangeHint()
    {
        string? first = Hint(InputActionIds.LibraryRate0);
        string? last = Hint(InputActionIds.LibraryRate5);
        return first is not null && last is not null && first.Length > 1 && last.Length == first.Length && first[..^1] == last[..^1] ? $"{first}…{last[^1]}" : first;
    }

    private static string RateAction(int stars) => stars switch
    {
        0 => InputActionIds.LibraryRate0,
        1 => InputActionIds.LibraryRate1,
        2 => InputActionIds.LibraryRate2,
        3 => InputActionIds.LibraryRate3,
        4 => InputActionIds.LibraryRate4,
        _ => InputActionIds.LibraryRate5,
    };

    public IReadOnlyCollection<LibraryAction> All => _actions.Values;

    public LibraryActionContext? ForMenu(object? target)
    {
        switch (target)
        {
            case IssueListRow row:
            {
                var ids = _vm.Selection.UnionForAction(row.Id);
                var rows = RowsFor(ids);
                return new LibraryActionContext
                {
                    Surface = LibraryActionSurface.Menu,
                    Target = LibraryTarget.Issues(ids),
                    Row = row,
                    AnchorId = row.Id,
                    IsRemote = row.IsRemote,
                    HasFile = ids.Count == 1 ? row.HasFile : rows.Any(r => r.HasFile) || row.HasFile,
                    SeriesIds = rows.Select(r => r.SeriesId).Append(row.SeriesId).Distinct().ToList(),
                };
            }

            case SeriesCardSample card:
            {
                var ids = _vm.SeriesSelection.UnionForAction(card.SeriesId);
                var cards = CardsFor(ids);
                return new LibraryActionContext
                {
                    Surface = LibraryActionSurface.Menu,
                    Target = LibraryTarget.Series(ids),
                    Card = card,
                    AnchorId = card.SeriesId,
                    IsRemote = card.IsRemote,
                    HasFile = ids.Count == 1 ? card.HasFile : cards.Any(c => c.HasFile) || card.HasFile,
                    SeriesIds = ids,
                };
            }

            default:
                return null;
        }
    }

    public LibraryActionContext? ForSelection()
    {
        if (_vm.Selection.Count > 0)
        {
            var ids = OrderedSelection(_vm.Selection.SelectedIds, _vm.VisibleIssueRows.Select(r => r.Id));
            var rows = RowsFor(ids);
            return new LibraryActionContext
            {
                Surface = LibraryActionSurface.Bar,
                Target = LibraryTarget.Issues(ids),
                AnchorId = ids[0],
                HasFile = rows.Any(r => r.HasFile),
                SeriesIds = rows.Select(r => r.SeriesId).Distinct().ToList(),
            };
        }

        if (_vm.SeriesSelection.Count > 0)
        {
            var ids = OrderedSelection(_vm.SeriesSelection.SelectedIds, _vm.VisibleSeriesCards.Select(c => c.SeriesId));
            return new LibraryActionContext
            {
                Surface = LibraryActionSurface.Bar,
                Target = LibraryTarget.Series(ids),
                AnchorId = ids[0],
                HasFile = CardsFor(ids).Any(c => c.HasFile),
                SeriesIds = ids,
            };
        }

        return null;
    }

    public IReadOnlyList<ContextMenuEntry> BuildMenu(LibraryActionContext context)
    {
        string[] order = (context.IsSeries, context.IsRemote) switch
        {
            (false, false) => IssueMenuOrder,
            (false, true) => RemoteIssueMenuOrder,
            (true, false) => SeriesMenuOrder,
            (true, true) => RemoteSeriesMenuOrder,
        };

        var entries = new List<ContextMenuEntry?>();
        foreach (string id in order)
        {
            entries.Add(id == Sep ? ContextMenuEntry.Separator : BuildAction(id, context));
        }

        return ContextMenuEntry.Compact(entries);
    }

    public IReadOnlyList<LibraryBarItem> BuildBar(LibraryActionContext context)
    {
        var items = new List<LibraryBarItem>();
        bool trailing = false;
        foreach (string id in context.IsSeries ? SeriesBarOrder : IssueBarOrder)
        {
            if (id == Trail)
            {
                trailing = true;
                continue;
            }

            if (id == Sep)
            {
                if (items.Count > 0 && !items[^1].IsSeparator)
                {
                    items.Add(new LibraryBarItem(null, true, trailing, null));
                }

                continue;
            }

            if (BuildAction(id, context) is { } entry)
            {
                items.Add(new LibraryBarItem(entry, false, trailing, id));
            }
        }

        while (items.Count > 0 && items[^1].IsSeparator)
        {
            items.RemoveAt(items.Count - 1);
        }

        return items;
    }

    public bool TryGetKeyCommand(string inputActionId, out ICommand? command, out object? parameter)
    {
        command = null;
        parameter = null;
        if (!KeyActions.TryGetValue(inputActionId, out var match) || ForSelection() is not { } context || BuildAction(match.ActionId, context) is not { } entry)
        {
            return false;
        }

        if (match.Child is { } childHeader)
        {
            entry = entry.Children?.FirstOrDefault(c => c.Header == childHeader) ?? entry;
            if (entry.Header != childHeader)
            {
                return false;
            }
        }

        if (!entry.IsEnabled || entry.Command is null || !entry.Command.CanExecute(entry.CommandParameter))
        {
            return false;
        }

        command = entry.Command;
        parameter = entry.CommandParameter;
        return true;
    }

    private ContextMenuEntry? BuildAction(string id, LibraryActionContext context)
    {
        if (!_actions.TryGetValue(id, out var action))
        {
            return null;
        }

        var kind = (context.IsSeries, context.IsRemote) switch
        {
            (false, false) => LibraryActionTargets.Issue,
            (false, true) => LibraryActionTargets.RemoteIssue,
            (true, false) => LibraryActionTargets.Series,
            (true, true) => LibraryActionTargets.RemoteSeries,
        };

        return (action.AppliesTo & kind) == 0 ? null : action.Build(context);
    }

    private IEnumerable<LibraryAction> CreateActions()
    {
        const LibraryActionTargets issue = LibraryActionTargets.Issue;
        const LibraryActionTargets series = LibraryActionTargets.Series;
        const LibraryActionTargets local = LibraryActionTargets.Local;

        yield return new("open", local | LibraryActionTargets.RemoteIssue | LibraryActionTargets.RemoteSeries, c => c switch
        {
            { IsMenu: false } => null,
            { Row: { } row } => ContextMenuEntry.Item("Open", _vm.IssueList.OpenIssueCommand, row, Symbol.Open, inputGesture: "Enter"),
            { Card: { } card } => ContextMenuEntry.Item("Open Series", _vm.SelectCardCommand, card, Symbol.Open),
            _ => null,
        });

        yield return new("edit", local, c => c.IsMenu
            ? c.IsSeries
                ? ContextMenuEntry.Item(c.IsMulti ? $"Bulk Edit {c.Count} Series…" : "Bulk Edit…", _vm.BulkEditTargetCommand, c.Target, Symbol.Edit, inputGesture: Hint(InputActionIds.LibraryEdit))
                : ContextMenuEntry.Item("Edit Properties…", _vm.EditIssuePropertiesCommand, c.AnchorId, Symbol.Info, inputGesture: Hint(InputActionIds.LibraryEdit))
            : ContextMenuEntry.Item("Bulk Edit", _vm.BulkEditTargetCommand, c.Target, Symbol.Edit, inputGesture: Hint(InputActionIds.LibraryEdit)));

        yield return new("rating", issue, BuildRating);

        yield return new("detail-layout", series, BuildDetailLayout);

        yield return new("mark", local | LibraryActionTargets.RemoteIssue, c =>
        {
            var children = new List<ContextMenuEntry?>
            {
                ContextMenuEntry.Item("Read", _vm.MarkTargetReadCommand, c.Target, Symbol.CheckmarkCircle, inputGesture: Hint(InputActionIds.LibraryMarkRead)),
                ContextMenuEntry.Item("Unread", _vm.MarkTargetUnreadCommand, c.Target, Symbol.Circle, inputGesture: Hint(InputActionIds.LibraryMarkUnread)),
            };
            if (c is { Row: { } row, Count: 1 })
            {
                children.Add(ContextMenuEntry.Item("Read up to here", _vm.MarkReadUpToHereCommand, row.Id, Symbol.ArrowCircleDown,
                    isEnabled: LibraryScreenViewModel.CanMarkReadUpTo(row)));
            }

            return ContextMenuEntry.SubMenu(c.IsMulti ? $"Mark {c.Count} as" : "Mark as", children, Symbol.Checkmark);
        });

        yield return new("bar-mark-read", local, c =>
            ContextMenuEntry.Item(c.IsMulti ? $"Mark {c.Count} as read" : "Mark as read", _vm.MarkTargetReadCommand, c.Target, Symbol.CheckmarkCircle, inputGesture: Hint(InputActionIds.LibraryMarkRead)));

        yield return new("bar-mark-unread", local, c =>
            ContextMenuEntry.Item(c.IsMulti ? $"Mark {c.Count} as unread" : "Mark as unread", _vm.MarkTargetUnreadCommand, c.Target, Symbol.Circle, inputGesture: Hint(InputActionIds.LibraryMarkUnread)));

        yield return new("add-list", local, c =>
            ContextMenuEntry.SubMenu(c.IsMulti ? $"Add {c.Count} to Reading List" : "Add to Reading List", ReadingListChildren(c), Symbol.TextBulletListAdd));

        yield return new("add-collection", local, c =>
            ContextMenuEntry.SubMenu(c.IsMulti ? $"Add {c.Count} to Collection" : "Add to Collection", CollectionChildren(c), Symbol.CollectionsAdd));

        yield return new("add-to", local, c => ContextMenuEntry.SubMenu(
            c.IsMulti ? $"Add {c.Count} to" : "Add to",
            new[]
            {
                ContextMenuEntry.SubMenu("Reading List", ReadingListChildren(c), Symbol.TextBulletListAdd),
                ContextMenuEntry.SubMenu("Collection", CollectionChildren(c), Symbol.CollectionsAdd),
            },
            Symbol.CollectionsAdd));

        yield return new("remove-collection", local, c =>
        {
            if (_vm.ActiveCollectionName is not { } name)
            {
                return null;
            }

            var seriesIds = c.IsSeries ? c.Target.Ids : c.SeriesIds;
            if (!_vm.HasManualSeriesMember(seriesIds))
            {
                return RuleMatchedEntry();
            }

            string header = c.IsSeries
                ? (c.IsMulti ? $"Remove {c.Count} from {name}" : $"Remove from {name}")
                : (seriesIds.Count > 1 ? $"Remove {seriesIds.Count} series from {name}" : $"Remove series from {name}");
            return ContextMenuEntry.Item(header, _vm.RemoveTargetFromActiveCollectionCommand, c.Target, Symbol.SubtractCircle);
        });

        yield return new("show-in-list", issue, c =>
        {
            if (c is not { IsMenu: true, Row: { } row, Count: 1 })
            {
                return null;
            }

            var lists = _vm.ListsContaining(row.Id);
            IEnumerable<ContextMenuEntry?> children = lists.Count == 0
                ? new[] { ContextMenuEntry.Item("(Not in any list)", null, isEnabled: false) }
                : lists.Select(l => ContextMenuEntry.Item(l.Name, _vm.ShowInListCommand, l, l.IsCollection ? Symbol.CollectionsAdd : Symbol.TextBulletListAdd));
            return ContextMenuEntry.SubMenu("Show in List", children, Symbol.List);
        });

        yield return new("go-series", issue | LibraryActionTargets.RemoteIssue, c => c is { IsMenu: true, Row: { } row }
            ? ContextMenuEntry.Item("Go to Series", _vm.GoToSeriesCommand, row.SeriesId, Symbol.ArrowForward)
            : null);

        yield return new("series-setters", issue, c => c.IsMenu ? ContextMenuEntry.SubMenu(c.SeriesIds.Count > 1 ? $"{c.SeriesIds.Count} Series" : "Series", SeriesSetters(c), Symbol.Library) : null);
        yield return new("content-type", series, c => c.IsMenu ? SeriesSetters(c)[0] : null);
        yield return new("reading-direction", series, c => c.IsMenu ? SeriesSetters(c)[1] : null);
        yield return new("publication-status", series, c => c.IsMenu ? SeriesSetters(c)[2] : null);
        yield return new("reading-status", series, c => c.IsMenu ? SeriesSetters(c)[3] : null);

        yield return new("classify", series, c => ContextMenuEntry.Item(
            c.IsMulti ? $"Classify {c.Count} series from trackers" : "Classify from trackers", _vm.ClassifyTargetCommand, c.Target, Symbol.Tag));

        yield return new("scrape", local, c => c.IsSeries
            ? ContextMenuEntry.Item(c.IsMulti ? $"Scrape {c.Count} series…" : "Scrape…", _vm.ScrapeSeriesWithComicVineCommand, c.AnchorId, Symbol.ArrowDownload)
            : ContextMenuEntry.Item(c.IsMulti ? $"Scrape {c.Count}…" : "Scrape…", _vm.ScrapeWithComicVineCommand, c.AnchorId, Symbol.ArrowDownload));

        yield return new("scrape-organize", local, c => c.IsSeries
            ? ContextMenuEntry.Item(c.IsMulti ? $"Scrape and organize {c.Count} series…" : "Scrape and organize…", _vm.ScrapeAndOrganizeSeriesCommand, c.AnchorId, Symbol.ArrowSync)
            : ContextMenuEntry.Item(c.IsMulti ? $"Scrape and organize {c.Count}…" : "Scrape and organize…", _vm.ScrapeAndOrganizeCommand, c.AnchorId, Symbol.ArrowSync));

        yield return new("restore-series-name", series, c => !c.IsMulti && _vm.NameBeforeScrape(c.AnchorId) is { } before
            ? ContextMenuEntry.Item($"Restore name “{before}”", _vm.RestoreSeriesNameCommand, c.AnchorId, Symbol.History)
            : null);
        yield return new("allow-series-split", series, c => !c.IsMulti && _vm.IsKeptTogether(c.AnchorId)
            ? ContextMenuEntry.Item("Let scrapes split this series", _vm.AllowSeriesSplitCommand, c.AnchorId, Symbol.ArrowSplit)
            : null);

        yield return new("organize", local, c => c.IsSeries
            ? ContextMenuEntry.Item(c.IsMulti ? $"Organize {c.Count} series…" : "Organize…", _vm.OrganizeSeriesWithProfileCommand, c.AnchorId, Symbol.FolderArrowRight)
            : ContextMenuEntry.Item(c.IsMulti ? $"Organize {c.Count}…" : "Organize…", _vm.OrganizeWithProfileCommand, c.AnchorId, Symbol.FolderArrowRight));

        yield return new("copy-data", issue | LibraryActionTargets.RemoteIssue, c =>
            ContextMenuEntry.Item("Copy Data", _vm.CopyDataCommand, c.Target, Symbol.Copy, inputGesture: Hint(InputActionIds.LibraryCopyData)));

        yield return new("paste-data", issue, c =>
            ContextMenuEntry.Item(c.IsMulti ? $"Paste Data onto {c.Count}…" : "Paste Data…", _vm.PasteDataCommand, c.Target, Symbol.ClipboardPaste,
                isEnabled: _vm.HasMetadataClipboard, inputGesture: Hint(InputActionIds.LibraryPasteData)));

        yield return new("clear-data", issue, c =>
            ContextMenuEntry.Item(c.IsMulti ? $"Clear Data of {c.Count}…" : "Clear Data…", _vm.ClearDataCommand, c.Target, Symbol.Eraser));

        yield return new("tidy", local, c =>
        {
            string of = c.IsMulti ? (c.IsSeries ? $" ({c.Count} series)" : $" ({c.Count})") : string.Empty;
            var children = new List<ContextMenuEntry>();
            if (!c.IsSeries)
            {
                children.Add(ContextMenuEntry.Item("Commit proposed values", _vm.CommitProposedValuesCommand, c.Target, Symbol.CheckmarkCircle));
            }

            children.Add(ContextMenuEntry.Item("Complete count", _vm.CompleteSeriesCountCommand, c.Target, Symbol.NumberSymbol));
            children.Add(ContextMenuEntry.Item("Guess format from name", _vm.GuessFormatFromNameCommand, c.Target, Symbol.Tag));
            children.Add(ContextMenuEntry.Item("Find scanner from file name", _vm.FindScannerFromFileNameCommand, c.Target, Symbol.ScanText, isEnabled: c.HasFile));
            if (!c.IsSeries)
            {
                children.Add(ContextMenuEntry.Item("First page is an ad…", _vm.MarkFirstPageAsAdCommand, c.Target, Symbol.DocumentDismiss));
            }

            return ContextMenuEntry.SubMenu("Tidy up" + of, children, Symbol.Wand);
        });

        yield return new("write-files", local, c =>
        {
            if (!_vm.CanWriteMetadataToFiles)
            {
                return null;
            }

            return c.IsSeries
                ? ContextMenuEntry.Item(c.IsMulti ? $"Write metadata to {c.Count} series' files" : "Write metadata to files", _vm.WriteSeriesMetadataToFilesCommand, c.AnchorId, Symbol.Save)
                : ContextMenuEntry.Item(c.IsMulti ? $"Write metadata to {c.Count} files" : "Write metadata to file", _vm.WriteIssueMetadataToFilesCommand, c.AnchorId, Symbol.Save, isEnabled: c.HasFile);
        });

        yield return new("refresh", local, c => ContextMenuEntry.SubMenu(
            "Refresh",
            new[]
            {
                ContextMenuEntry.Item("Refresh thumbnails", _vm.RefreshThumbnailsCommand, c.Target, Symbol.ArrowSync, isEnabled: c.HasFile),
                ContextMenuEntry.Item("Re-read info from file…", _vm.RereadFromFileCommand, c.Target, Symbol.DocumentArrowDown, isEnabled: c.HasFile),
            },
            Symbol.ArrowSync));

        yield return new("merge", series, c => c.Count >= 2
            ? ContextMenuEntry.Item($"Merge {c.Count} series…", _vm.MergeSeriesCommand, c.Target, Symbol.Merge)
            : null);

        yield return new("reveal", local, c =>
            ContextMenuEntry.Item("Show in Explorer", _vm.RevealTargetCommand, c.Target, Symbol.FolderOpen, isEnabled: c.HasFile, inputGesture: Hint(InputActionIds.LibraryReveal)));

        yield return new("copy-paths", local, c =>
            ContextMenuEntry.Item(!c.IsSeries && c.Count == 1 ? "Copy file path" : "Copy file paths", _vm.CopyFilePathsCommand, c.Target, Symbol.DocumentCopy,
                isEnabled: c.HasFile, inputGesture: Hint(InputActionIds.LibraryCopyPaths)));

        yield return new("compare", issue, c => c is { IsMenu: true, Count: 2 }
            ? ContextMenuEntry.Item("Compare files…", _vm.CompareSelectedIssuesCommand, c.AnchorId, Symbol.ArrowSwap)
            : null);

        yield return new("plugins", local, c => ContextMenuEntry.SubMenu(
            "Plugins",
            _vm.LibraryPluginCommands.Where(p => p.ShowsInMenu(Paperbunkr.Plugins.Command.MenuNames.Library))
                .Select(p => ContextMenuEntry.Item(p.Name, _vm.RunLibraryPluginOnTargetCommand, (c.Target, p), inputGesture: Hint(Paperbunkr.App.Services.Input.PluginInputActions.IdFor(p)))),
            Symbol.PuzzlePiece,
            isVisible: _vm.LibraryPluginCommands.Any(p => p.ShowsInMenu(Paperbunkr.Plugins.Command.MenuNames.Library))));

        yield return new("select-all", local | LibraryActionTargets.RemoteIssue | LibraryActionTargets.RemoteSeries, c => c.IsMenu
            ? ContextMenuEntry.Item("Select All", c.IsSeries ? _vm.SelectAllVisibleSeriesCommand : _vm.SelectAllVisibleIssuesCommand, icon: Symbol.SelectAllOn, inputGesture: Hint(InputActionIds.LibrarySelectAll))
            : null);

        yield return new("invert", local | LibraryActionTargets.RemoteIssue | LibraryActionTargets.RemoteSeries, c => c.IsMenu
            ? ContextMenuEntry.Item("Invert Selection", _vm.InvertSelectionCommand, icon: Symbol.SelectAllOff)
            : null);

        yield return new("clear-selection", local | LibraryActionTargets.RemoteIssue | LibraryActionTargets.RemoteSeries, c => c.IsMenu
            ? ContextMenuEntry.Item("Clear Selection", _vm.ClearAnySelectionCommand, icon: Symbol.SelectAllOff, isEnabled: _vm.HasAnySelection)
            : ContextMenuEntry.Item("Clear selection", _vm.ClearAnySelectionCommand, icon: Symbol.Dismiss, inputGesture: "Esc"));

        yield return new("delete", local, c =>
        {
            int n = c.Count;
            return c.IsSeries
                ? ContextMenuEntry.SubMenu(
                    c.IsMulti ? $"Delete {n} Series…" : "Delete Series…",
                    new[]
                    {
                        ContextMenuEntry.Item(n > 1 ? $"Remove {n} series from the library, keep the files" : "Remove from the library, keep the files", _vm.RemoveSeriesKeepFilesCommand, c.AnchorId),
                        ContextMenuEntry.Item(n > 1 ? $"Yes, delete {n} series" : "Yes, delete this series", _vm.DeleteSeriesCommand, c.AnchorId),
                    },
                    Symbol.Delete,
                    isDanger: true)
                : ContextMenuEntry.SubMenu(
                    c.IsMulti ? $"Delete {n} comics…" : "Delete…",
                    new[]
                    {
                        ContextMenuEntry.Item(n > 1 ? $"Remove {n} from the library, keep the files" : "Remove from the library, keep the file", _vm.RemoveIssueKeepFileCommand, c.AnchorId),
                        ContextMenuEntry.Item(n > 1 ? $"Yes, delete {n} issues" : "Yes, delete this issue", _vm.DeleteIssueCommand, c.AnchorId),
                    },
                    Symbol.Delete,
                    isDanger: true);
        });
    }

    private ContextMenuEntry? BuildDetailLayout(LibraryActionContext c)
    {
        if (c is not { IsMenu: true, Count: 1, Card: { } card })
        {
            return null;
        }

        bool manga = card.IsMangaFamily;
        if ((manga ? _vm.MangaDetailLayouts : _vm.ComicDetailLayouts) is not { } layouts)
        {
            return null;
        }

        bool followsDefault = !layouts.HasAssignment(ListLayoutsViewModel.SeriesKey(card.SeriesId));
        int? current = followsDefault ? null : layouts.SeriesLayoutId(card.SeriesId);
        var children = new List<ContextMenuEntry?>
        {
            ContextMenuEntry.Item("Follow the default", _vm.SetSeriesDetailLayoutCommand,
                new LibraryScreenViewModel.DetailLayoutChoice(card.SeriesId, null, manga), isChecked: followsDefault),
        };
        if (layouts.Layouts.Count > 0)
        {
            children.Add(ContextMenuEntry.Separator);
            children.AddRange(layouts.Layouts.Select(row => ContextMenuEntry.Item(row.Name, _vm.SetSeriesDetailLayoutCommand,
                new LibraryScreenViewModel.DetailLayoutChoice(card.SeriesId, row.Id, manga), isChecked: current == row.Id)));
        }

        return ContextMenuEntry.SubMenu("Detail layout", children, Symbol.Grid);
    }

    private ContextMenuEntry? BuildRating(LibraryActionContext c)
    {
        int? common = _vm.CommonRating(c.Target.Ids);
        var children = new List<ContextMenuEntry?>
        {
            ContextMenuEntry.Item("None", _vm.SetRatingCommand, (c.Target, (int?)null), isChecked: common == 0, inputGesture: Hint(InputActionIds.LibraryRate0)),
        };
        for (int stars = 1; stars <= 5; stars++)
        {
            children.Add(ContextMenuEntry.Item(stars == 1 ? "1 Star" : $"{stars} Stars", _vm.SetRatingCommand, (c.Target, (int?)stars),
                Symbol.Star, isChecked: common == stars, inputGesture: Hint(RateAction(stars))));
        }

        if (c.Count == 1)
        {
            children.Add(ContextMenuEntry.Separator);
            children.Add(ContextMenuEntry.Item("Quick Rate…", _vm.OpenQuickRateCommand, c.Target.Ids[0], Symbol.Star));
        }

        var menu = ContextMenuEntry.SubMenu(c.IsMulti ? $"Rate {c.Count}" : "My Rating", children, Symbol.Star);
        return menu is null ? null : menu with { InputGesture = RatingRangeHint() };
    }

    private IReadOnlyList<ContextMenuEntry?> SeriesSetters(LibraryActionContext c)
    {
        var seriesIds = c.SeriesIds;
        var labels = SeriesLabels(c);
        string? Common(Func<(string? ContentType, string? Status, string? Reading, string? Direction), string?> pick)
        {
            var values = labels.Select(pick).Distinct().ToList();
            return values.Count == 1 ? values[0] : null;
        }

        bool mangaFamily = c.Row?.IsMangaFamily ?? c.Card?.IsMangaFamily ?? false;
        return new[]
        {
            ContextMenuEntry.SubMenu("Content Type", Radios(Common(l => l.ContentType), _vm.SetSeriesContentTypeForCommand, seriesIds,
                ("Comic", ContentType.Comic), ("Manga", ContentType.Manga), ("Manhua", ContentType.Manhua), ("Manhwa", ContentType.Manhwa))),
            ContextMenuEntry.SubMenu("Reading Direction", Radios(Common(l => l.Direction), _vm.SetSeriesReadingModeForCommand, seriesIds,
                ("Left to Right", ReadingMode.LeftToRight), ("Right to Left", ReadingMode.RightToLeft)), isVisible: mangaFamily),
            ContextMenuEntry.SubMenu("Publication Status", Radios(Common(l => l.Status), _vm.SetSeriesStatusForCommand, seriesIds,
                ("Unknown", SeriesStatus.Unknown), ("Ongoing", SeriesStatus.Ongoing), ("Completed", SeriesStatus.Completed),
                ("Cancelled", SeriesStatus.Cancelled), ("Hiatus", SeriesStatus.Hiatus))),
            ContextMenuEntry.SubMenu("Reading Status", Radios(Common(l => l.Reading), _vm.SetSeriesReadingStatusForCommand, seriesIds,
                ("Unknown", ReadingStatus.Unknown), ("Planned", ReadingStatus.Planned), ("Reading", ReadingStatus.Reading),
                ("Completed", ReadingStatus.Completed), ("Paused", ReadingStatus.Paused), ("Dropped", ReadingStatus.Dropped),
                ("Re-reading", ReadingStatus.ReReading))),
        };
    }

    private static IEnumerable<ContextMenuEntry?> Radios<TEnum>(string? current, ICommand command, IReadOnlyList<int> seriesIds,
        params (string Header, TEnum Value)[] options) where TEnum : struct, Enum =>
        options.Select(o => ContextMenuEntry.Item(o.Header, command, (seriesIds, o.Value),
            isChecked: string.Equals(current, o.Value.ToString(), StringComparison.Ordinal)));

    private List<(string? ContentType, string? Status, string? Reading, string? Direction)> SeriesLabels(LibraryActionContext c)
    {
        if (c.IsSeries)
        {
            var cards = CardsFor(c.Target.Ids);
            if (c.Card is { } clicked && cards.All(x => x.SeriesId != clicked.SeriesId))
            {
                cards.Add(clicked);
            }

            return cards.GroupBy(x => x.SeriesId).Select(g => g.First())
                .Select(x => ((string?)x.ContentTypeLabel, x.SeriesStatusLabel, x.ReadingStatusLabel, x.ReadingDirectionLabel)).ToList();
        }

        var rows = RowsFor(c.Target.Ids);
        if (c.Row is { } row && rows.All(r => r.Id != row.Id))
        {
            rows.Add(row);
        }

        return rows.GroupBy(r => r.SeriesId).Select(g => g.First())
            .Select(r => ((string?)r.ContentTypeLabel, r.SeriesStatusLabel, r.ReadingStatusLabel, r.ReadingDirectionLabel)).ToList();
    }

    private IEnumerable<ContextMenuEntry?> ReadingListChildren(LibraryActionContext c)
    {
        foreach (var list in _vm.ReadingLists)
        {
            yield return ContextMenuEntry.Item(list.Name, _vm.AddTargetToReadingListCommand, (c.Target, list.Id));
        }

        if (_vm.ReadingLists.Count > 0)
        {
            yield return ContextMenuEntry.Separator;
        }

        yield return ContextMenuEntry.Item("New List…", _vm.CreateReadingListAndAddTargetCommand, c.Target);
    }

    private IEnumerable<ContextMenuEntry?> CollectionChildren(LibraryActionContext c) => CollectionEntries(_vm, c.Target, c.AnchorId);

    internal static IEnumerable<ContextMenuEntry?> CollectionEntries(LibraryScreenViewModel vm, LibraryTarget target, int anchorId)
    {
        var add = target.IsSeries ? vm.AddSeriesToCollectionCommand : vm.AddIssueToCollectionCommand;
        var create = target.IsSeries ? vm.CreateCollectionAndAddSeriesCommand : vm.CreateCollectionAndAddIssueCommand;
        var held = vm.CollectionsHolding(target);
        foreach (var collection in vm.Collections)
        {
            yield return held.Contains(collection.Id)
                ? ContextMenuEntry.Item(collection.Name, vm.RemoveTargetFromCollectionCommand, (target, collection.Id), isChecked: true)
                : ContextMenuEntry.Item(collection.Name, add, (anchorId, collection.Id));
        }

        if (vm.Collections.Count > 0)
        {
            yield return ContextMenuEntry.Separator;
        }

        yield return ContextMenuEntry.Item("New collection…", create, anchorId);
    }

    internal static ContextMenuEntry RuleMatchedEntry() =>
        ContextMenuEntry.Item("Matched by this collection's rule", null, icon: Symbol.SubtractCircle, isEnabled: false);

    public IReadOnlyList<LibraryBarItem> BuildMemberBar()
    {
        var remove = _vm.SelectedMembers.Any(t => !t.IsRuleMatched)
            ? ContextMenuEntry.Item("Remove from collection", _vm.RemoveMemberSelectionCommand, icon: Symbol.SubtractCircle)
            : RuleMatchedEntry();
        var clear = ContextMenuEntry.Item("Clear selection", _vm.ClearAnySelectionCommand, icon: Symbol.Dismiss, inputGesture: "Esc");
        return new[]
        {
            new LibraryBarItem(remove, false, false, "remove-collection"),
            new LibraryBarItem(clear, false, true, "clear-selection"),
        };
    }

    private List<IssueListRow> RowsFor(IReadOnlyList<int> ids)
    {
        var set = ids.ToHashSet();
        return _vm.VisibleIssueRows.Where(r => set.Contains(r.Id)).ToList();
    }

    private List<SeriesCardSample> CardsFor(IReadOnlyList<int> ids)
    {
        var set = ids.ToHashSet();
        return _vm.VisibleSeriesCards.Where(c => set.Contains(c.SeriesId)).ToList();
    }

    private static IReadOnlyList<int> OrderedSelection(IReadOnlySet<int> selected, IEnumerable<int> visibleOrder) =>
        visibleOrder.Where(selected.Contains).Concat(selected).Distinct().ToList();
}
