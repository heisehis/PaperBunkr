using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public interface IOpenBooksManager
{
    bool Open(Issue issue, int page);

    bool OpenFile(string file, int page);

    bool IsOpen(Issue issue);
}
