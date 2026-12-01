using System;
using System.Collections.Generic;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public sealed class TileSelectionController<TCard> where TCard : class, ISelectableCard
{
    private readonly HashSet<int> _selectedIds = new();
    private int? _lastToggledIndex;

    public IReadOnlySet<int> SelectedIds => _selectedIds;

    public int Count => _selectedIds.Count;

    public bool IsSelected(int id) => _selectedIds.Contains(id);

    public void Toggle(IList<TCard> orderedItems, TCard item, bool isShiftHeld)
    {
        int index = orderedItems.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        if (isShiftHeld && _lastToggledIndex is int lastIndex)
        {
            int start = Math.Min(lastIndex, index);
            int end = Math.Max(lastIndex, index);
            for (int i = start; i <= end; i++)
            {
                orderedItems[i].IsSelected = true;
                _selectedIds.Add(orderedItems[i].Id);
            }
        }
        else
        {
            item.IsSelected = !item.IsSelected;
            if (item.IsSelected)
            {
                _selectedIds.Add(item.Id);
            }
            else
            {
                _selectedIds.Remove(item.Id);
            }
        }

        _lastToggledIndex = index;
    }

    public void ReplaceSelection(IList<TCard> orderedItems, TCard item, IEnumerable<IEnumerable<TCard>> allVisibleItems)
    {
        int index = orderedItems.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        foreach (var list in allVisibleItems)
        {
            foreach (var card in list)
            {
                card.IsSelected = false;
            }
        }

        _selectedIds.Clear();
        item.IsSelected = true;
        _selectedIds.Add(item.Id);
        _lastToggledIndex = index;
    }

    public void SelectAll(IEnumerable<TCard> items)
    {
        foreach (var item in items)
        {
            item.IsSelected = true;
            _selectedIds.Add(item.Id);
        }
    }

    public void Clear(IEnumerable<TCard>? visibleItems = null)
    {
        if (visibleItems is not null)
        {
            foreach (var item in visibleItems)
            {
                if (_selectedIds.Contains(item.Id))
                {
                    item.IsSelected = false;
                }
            }
        }

        _selectedIds.Clear();
        _lastToggledIndex = null;
    }

    public bool PruneTo(IReadOnlySet<int> visibleIds)
    {
        int removed = _selectedIds.RemoveWhere(id => !visibleIds.Contains(id));
        if (removed > 0)
        {
            _lastToggledIndex = null;
        }

        return removed > 0;
    }

    public void InvertWithin(IEnumerable<TCard> visibleItems)
    {
        foreach (var item in visibleItems)
        {
            bool nowSelected = !_selectedIds.Contains(item.Id);
            item.IsSelected = nowSelected;
            if (nowSelected)
            {
                _selectedIds.Add(item.Id);
            }
            else
            {
                _selectedIds.Remove(item.Id);
            }
        }

        _lastToggledIndex = null;
    }

    public IReadOnlyList<int> UnionForAction(int rightClickedId)
    {
        if (_selectedIds.Count == 0)
        {
            return new[] { rightClickedId };
        }

        var union = new HashSet<int>(_selectedIds) { rightClickedId };
        return new List<int>(union);
    }
}
