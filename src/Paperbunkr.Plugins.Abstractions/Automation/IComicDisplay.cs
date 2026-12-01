using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public interface IComicDisplay
{
    Issue? CurrentBook { get; }

    int CurrentPageIndex { get; }

    int PageCount { get; }

    event Action<int>? CurrentPageIndexChanged;

    void NextPage();

    void PreviousPage();

    void GoToPage(int index);
}
