using System.Collections.ObjectModel;

namespace Paperbunkr.App.Models;

public sealed class IssueRunGroup
{
    public string? Header { get; init; }
    public string? Subtitle { get; init; }
    public int ReadCount { get; init; }
    public int TotalCount { get; init; }
    public string ProgressLabel => $"{ReadCount:N0} of {TotalCount:N0} read";
    public double ReadPercent => TotalCount > 0 ? 100.0 * ReadCount / TotalCount : 0;
    public bool HasStructure => TotalCount > 0;
    public bool IsFirstSection { get; init; }
    public string ReadLabel { get; init; } = "Read in order";
    public System.Windows.Input.ICommand? ReadCommand { get; init; }
    public System.Windows.Input.ICommand? SaveCommand { get; init; }

    public ObservableCollection<IssueCardSample> Items { get; init; } = new();
}
