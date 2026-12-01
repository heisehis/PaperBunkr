using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.ViewModels;

public sealed record LibraryListMembership(string Name, bool IsCollection, int Id);

public partial class LibraryScreenViewModel
{
    private Action<int> _goReadingList = _ => { };

    internal Action<int> GoReadingList
    {
        get => _goReadingList;
        set => _goReadingList = value;
    }

    internal IReadOnlyList<LibraryListMembership> ListsContaining(int issueId)
    {
        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(issueId);
        if (issue is null)
        {
            return Array.Empty<LibraryListMembership>();
        }

        var result = context.ReadingListItems
            .Where(i => i.IssueId == issueId)
            .Select(i => i.ReadingList!)
            .Distinct()
            .OrderBy(l => l.SortOrder)
            .Select(l => new { l.Id, l.Name })
            .ToList()
            .Select(l => new LibraryListMembership(l.Name, false, l.Id))
            .ToList();

        var manual = context.CollectionItems
            .Where(ci => ci.IssueId == issueId || ci.SeriesId == issue.SeriesId)
            .Select(ci => ci.CollectionId)
            .Distinct()
            .ToHashSet();

        foreach (var collection in CollectionOrdering.Apply(context.Collections).ToList())
        {
            bool contains = manual.Contains(collection.Id);
            if (!contains && collection.IsSmart)
            {
                contains = CollectionResolver.GetMembers(context, collection.Id).Any(m =>
                    (m.Kind == CollectionMemberKind.Issue && m.TargetId == issueId) ||
                    (m.Kind == CollectionMemberKind.Series && m.TargetId == issue.SeriesId));
            }

            if (contains)
            {
                result.Add(new LibraryListMembership(collection.Name, true, collection.Id));
            }
        }

        return result;
    }

    [RelayCommand]
    private void ShowInList(LibraryListMembership membership)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (membership.IsCollection)
            {
                SelectCollectionById(membership.Id);
            }
            else
            {
                _goReadingList(membership.Id);
            }
        });
    }
}
