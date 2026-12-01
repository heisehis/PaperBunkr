using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public sealed class NavigationHistoryService
{
    private readonly List<NavigationEntry> _entries = new();
    private int _cursor = -1;

    public string RootScreenKey { get; private set; } = "home";

    public void ResetRoot(string railScreenKey)
    {
        _entries.Clear();
        _cursor = -1;
        RootScreenKey = railScreenKey;
    }

    public void Push(NavigationEntry entry)
    {
        if (_cursor < _entries.Count - 1)
        {
            _entries.RemoveRange(_cursor + 1, _entries.Count - _cursor - 1);
        }

        _entries.Add(entry);
        _cursor = _entries.Count - 1;
    }

    public bool CanGoBack => _cursor >= 0;

    public bool CanGoForward => _cursor < _entries.Count - 1;

    public NavigationEntry? Back()
    {
        if (!CanGoBack)
        {
            return null;
        }

        _cursor--;
        return _cursor >= 0 ? _entries[_cursor] : null;
    }

    public NavigationEntry? Forward()
    {
        if (!CanGoForward)
        {
            return null;
        }

        _cursor++;
        return _entries[_cursor];
    }

    public NavigationEntry? JumpTo(int index)
    {
        _cursor = index;
        return index >= 0 && index < _entries.Count ? _entries[index] : null;
    }

    public IReadOnlyList<NavigationEntry> BreadcrumbTrail => _entries.Take(_cursor + 1).ToList();
}
