using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public interface IBrowser
{
    bool OpenNextComic();

    bool OpenPrevComic();

    bool OpenRandomComic();

    void SelectComics(IEnumerable<Issue> books);
}
