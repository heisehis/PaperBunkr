using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public class ListLayoutService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public ListLayoutService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal ListLayoutService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public IReadOnlyList<ListLayout> ListNamed(WorkspaceScreen screen)
    {
        using var context = _contextFactory();
        return context.ListLayouts
            .Where(l => l.Screen == screen)
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Id)
            .ToList();
    }

    public ListLayout SaveNamed(WorkspaceScreen screen, string name, string stateJson)
    {
        name = name.Trim();
        using var context = _contextFactory();
        var rows = context.ListLayouts.Where(l => l.Screen == screen).ToList();
        var existing = rows.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.StateJson = stateJson;
            context.SaveChanges();
            return existing;
        }

        var layout = new ListLayout
        {
            Screen = screen,
            Name = name,
            SortOrder = rows.Count == 0 ? 0 : rows.Max(l => l.SortOrder) + 1,
            StateJson = stateJson,
        };
        context.ListLayouts.Add(layout);
        context.SaveChanges();
        return layout;
    }

    public bool Rename(int id, string name)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return false;
        }

        using var context = _contextFactory();
        var layout = context.ListLayouts.FirstOrDefault(l => l.Id == id);
        if (layout is null)
        {
            return false;
        }

        bool taken = context.ListLayouts
            .Where(l => l.Screen == layout.Screen && l.Id != id)
            .AsEnumerable()
            .Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        if (taken)
        {
            return false;
        }

        layout.Name = name;
        context.SaveChanges();
        return true;
    }

    public void Delete(int id)
    {
        using var context = _contextFactory();
        var layout = context.ListLayouts.FirstOrDefault(l => l.Id == id);
        if (layout is null)
        {
            return;
        }

        context.ListLayouts.Remove(layout);
        context.SaveChanges();
    }

    public void Reorder(WorkspaceScreen screen, IReadOnlyList<int> orderedIds)
    {
        using var context = _contextFactory();
        var rows = context.ListLayouts.Where(l => l.Screen == screen).ToList();
        for (int i = 0; i < orderedIds.Count; i++)
        {
            var row = rows.FirstOrDefault(l => l.Id == orderedIds[i]);
            if (row is not null)
            {
                row.SortOrder = i;
            }
        }

        context.SaveChanges();
    }

    internal const string TemplatesSeededKey = "#templates";

    public void EnsureTemplatesSeeded(WorkspaceScreen screen, IReadOnlyList<(string Name, string StateJson)> templates)
    {
        using var context = _contextFactory();
        if (context.ListLayoutAssignments.Any(a => a.Screen == screen && a.SelectionKey == TemplatesSeededKey))
        {
            return;
        }

        var rows = context.ListLayouts.Where(l => l.Screen == screen).ToList();
        int order = rows.Count == 0 ? 0 : rows.Max(l => l.SortOrder) + 1;
        foreach (var (name, stateJson) in templates)
        {
            if (!rows.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                context.ListLayouts.Add(new ListLayout { Screen = screen, Name = name, SortOrder = order++, StateJson = stateJson });
            }
        }

        context.ListLayoutAssignments.Add(new ListLayoutAssignment { Screen = screen, SelectionKey = TemplatesSeededKey, StateJson = "{}" });
        context.SaveChanges();
    }

    public string? GetAssignment(WorkspaceScreen screen, string selectionKey)
    {
        using var context = _contextFactory();
        return context.ListLayoutAssignments
            .Where(a => a.Screen == screen && a.SelectionKey == selectionKey)
            .Select(a => a.StateJson)
            .FirstOrDefault();
    }

    public void SetAssignment(WorkspaceScreen screen, string selectionKey, string stateJson)
    {
        using var context = _contextFactory();
        var row = context.ListLayoutAssignments.FirstOrDefault(a => a.Screen == screen && a.SelectionKey == selectionKey);
        if (row is null)
        {
            context.ListLayoutAssignments.Add(new ListLayoutAssignment { Screen = screen, SelectionKey = selectionKey, StateJson = stateJson });
        }
        else
        {
            row.StateJson = stateJson;
        }

        context.SaveChanges();
    }

    public void ClearAssignment(WorkspaceScreen screen, string selectionKey)
    {
        using var context = _contextFactory();
        var row = context.ListLayoutAssignments.FirstOrDefault(a => a.Screen == screen && a.SelectionKey == selectionKey);
        if (row is not null)
        {
            context.ListLayoutAssignments.Remove(row);
            context.SaveChanges();
        }
    }

    public void SetOnAllLists(WorkspaceScreen screen, string stateJson)
    {
        using var context = _contextFactory();
        var rows = context.ListLayoutAssignments.Where(a => a.Screen == screen).ToList();
        context.ListLayoutAssignments.RemoveRange(rows.Where(a => a.SelectionKey != ListLayoutAssignment.DefaultKey && a.SelectionKey != TemplatesSeededKey));
        var fallback = rows.FirstOrDefault(a => a.SelectionKey == ListLayoutAssignment.DefaultKey);
        if (fallback is null)
        {
            context.ListLayoutAssignments.Add(new ListLayoutAssignment { Screen = screen, SelectionKey = ListLayoutAssignment.DefaultKey, StateJson = stateJson });
        }
        else
        {
            fallback.StateJson = stateJson;
        }

        context.SaveChanges();
    }
}
