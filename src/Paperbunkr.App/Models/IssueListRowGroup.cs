using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public class IssueListRowGroup
{
    public required string Header { get; init; }

    public required ObservableCollection<IssueListRow> Items { get; init; }
}
