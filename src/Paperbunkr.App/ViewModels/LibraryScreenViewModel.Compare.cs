using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    public event Action<int, IReadOnlyList<int>>? CompareRequested;

    [RelayCommand]
    private void CompareSelectedIssues(int issueId)
    {
        var ids = Selection.UnionForAction(issueId).Distinct().ToList();
        if (ids.Count != 2)
        {
            _showToast("Select two comics to compare", "Compare puts two copies of one comic side by side.");
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var issues = context.Issues.Where(i => ids.Contains(i.Id)).ToList();
            if (issues.Count != 2 || issues.Any(i => string.IsNullOrEmpty(i.FilePath) || i.FileIsMissing || !System.IO.File.Exists(i.FilePath)))
            {
                _showToast("Can't compare these", "Both comics must be files on this computer.");
                return;
            }
        }

        CompareRequested?.Invoke(ids[0], [ids[1]]);
    }
}
