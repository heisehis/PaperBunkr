using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record CollectionRemovalRequest(
    int CollectionId,
    IReadOnlyList<int>? SeriesIds = null,
    IReadOnlyList<int>? IssueIds = null,
    IReadOnlyList<int>? BookIds = null,
    bool ThroughIssues = false);

public sealed class CollectionRemovalFlow(Func<IDialogService?> dialogs, Action<ToastRequest> showToast, Action reload)
{
    private const string Title = "Remove from collection";
    private const string Untouched = "They stay in your library and no files are touched.";
    private const int NamesShown = 5;

    public async Task RemoveAsync(CollectionRemovalRequest request, Action? onRemoved = null)
    {
        var seriesIds = (request.SeriesIds ?? Array.Empty<int>()).Distinct().ToList();
        var issueIds = (request.IssueIds ?? Array.Empty<int>()).Distinct().ToList();
        var bookIds = (request.BookIds ?? Array.Empty<int>()).Distinct().ToList();
        int requested = seriesIds.Count + issueIds.Count + bookIds.Count;
        if (requested == 0)
        {
            return;
        }

        string name;
        List<CollectionItem> manual;
        List<string> seriesNames;
        using (var context = PaperbunkrDb.CreateContext())
        {
            if (context.Collections.Find(request.CollectionId) is not { } collection)
            {
                return;
            }

            name = collection.Name;
            var series = seriesIds.ToHashSet();
            var issues = issueIds.ToHashSet();
            var books = bookIds.ToHashSet();
            manual = context.CollectionItems
                .AsNoTracking()
                .Where(ci => ci.CollectionId == request.CollectionId)
                .AsEnumerable()
                .Where(ci => (ci.SeriesId is int sid && series.Contains(sid))
                          || (ci.IssueId is int iid && issues.Contains(iid))
                          || (ci.BookId is int bid && books.Contains(bid)))
                .ToList();
            var manualSeries = manual.Where(ci => ci.SeriesId is not null).Select(ci => ci.SeriesId!.Value).ToList();
            seriesNames = context.Series.Where(s => manualSeries.Contains(s.Id)).Select(s => s.Name).AsEnumerable()
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        if (manual.Count == 0)
        {
            showToast(new ToastRequest("Nothing removed", requested == 1
                ? $"It's in “{name}” because it matches the collection's rule. Change the rule to exclude it."
                : $"They're in “{name}” because they match the collection's rule. Change the rule to exclude them."));
            return;
        }

        int skipped = requested - manual.Count;
        if (manual.Count >= 2 || request.ThroughIssues)
        {
            if (dialogs() is not { } service
                || !await service.ConfirmAsync(ConfirmMessage(name, manual.Count, skipped, request.ThroughIssues, seriesNames), Title, confirmLabel: "Remove"))
            {
                return;
            }
        }

        CollectionRemoval removal;
        string what;
        int stillMatched = 0;
        using (var context = PaperbunkrDb.CreateContext())
        {
            removal = CollectionService.RemoveTargets(context, request.CollectionId, seriesIds, issueIds, bookIds);
            if (removal.Count == 0)
            {
                return;
            }

            what = Describe(context, removal);
            if (context.Collections.Find(request.CollectionId) is { IsSmart: true })
            {
                var members = CollectionResolver.GetMembers(context, request.CollectionId);
                stillMatched = removal.Items.Count(item => members.Any(m => m.CollectionItemId is null && IsSameTarget(m, item)));
            }
        }

        onRemoved?.Invoke();
        Dispatcher.UIThread.Post(reload);

        var sentences = new List<string> { $"Removed {what} from “{name}”." };
        if (skipped > 0)
        {
            sentences.Add($"{skipped} matched by its rule {(skipped == 1 ? "was" : "were")} left.");
        }

        if (stillMatched > 0)
        {
            sentences.Add(stillMatched == 1 ? "1 still shows because it matches the rule." : $"{stillMatched} still show because they match the rule.");
        }

        bool undone = false;
        var undo = new RelayCommand(() =>
        {
            if (!undone)
            {
                undone = true;
                Undo(removal, name);
            }
        });
        showToast(new ToastRequest("Removed from collection", string.Join(" ", sentences), Actions: new[] { new ToastAction("Undo", undo) }));
    }

    private void Undo(CollectionRemoval removal, string name)
    {
        int restored;
        using (var context = PaperbunkrDb.CreateContext())
        {
            restored = CollectionService.Restore(context, removal);
        }

        Dispatcher.UIThread.Post(reload);
        showToast(restored == 0
            ? new ToastRequest("Nothing to restore", $"“{name}” has changed since the removal.")
            : new ToastRequest("Restored", $"Put {restored} back in “{name}”."));
    }

    private static string ConfirmMessage(string name, int count, int skipped, bool throughIssues, IReadOnlyList<string> seriesNames)
    {
        string message;
        if (throughIssues)
        {
            if (seriesNames.Count == 1)
            {
                message = $"Remove the series “{seriesNames[0]}” from “{name}”? All of its issues leave the collection. {Untouched}";
            }
            else
            {
                string listed = string.Join(", ", seriesNames.Take(NamesShown));
                if (seriesNames.Count > NamesShown)
                {
                    listed += $" and {seriesNames.Count - NamesShown} more";
                }

                message = $"Remove {seriesNames.Count} series from “{name}” ({listed})? All of their issues leave the collection. {Untouched}";
            }
        }
        else
        {
            message = $"Remove {count} items from “{name}”? {Untouched}";
        }

        return skipped > 0 ? $"{message} {skipped} matched by its rule will be left." : message;
    }

    private static string Describe(PaperbunkrDbContext context, CollectionRemoval removal)
    {
        if (removal.Count > 1)
        {
            return removal.Items.All(i => i.SeriesId is not null) ? $"{removal.Count} series" : $"{removal.Count} items";
        }

        var item = removal.Items[0];
        if (item.SeriesId is int seriesId && context.Series.Find(seriesId) is { } series)
        {
            return $"“{series.Name}”";
        }

        if (item.IssueId is int issueId && context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId) is { } issue)
        {
            string number = string.IsNullOrWhiteSpace(issue.Number) ? string.Empty : $" #{issue.Number}";
            return $"“{issue.Series?.Name ?? "Unknown series"}{number}”";
        }

        if (item.BookId is int bookId && context.Books.Find(bookId) is { } book)
        {
            return $"“{book.Title}”";
        }

        return "1 item";
    }

    private static bool IsSameTarget(CollectionMember member, CollectionRemovedItem item) => member.Kind switch
    {
        CollectionMemberKind.Series => item.SeriesId == member.TargetId,
        CollectionMemberKind.Issue => item.IssueId == member.TargetId,
        _ => item.BookId == member.TargetId,
    };
}
