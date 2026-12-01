using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;

namespace Paperbunkr.App.Models;

public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public BulkObservableCollection()
    {
    }

    public BulkObservableCollection(IEnumerable<T> items)
        : base(items)
    {
    }

    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        CheckReentrancy();

        IReadOnlyList<T> source = items is IReadOnlyList<T> list && !ReferenceEquals(items, this)
            ? list
            : items.ToList();

        bool wasEmpty = Items.Count == 0;
        if (wasEmpty && source.Count == 0)
        {
            return;
        }

        Items.Clear();
        for (int i = 0; i < source.Count; i++)
        {
            Items.Add(source[i]);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
