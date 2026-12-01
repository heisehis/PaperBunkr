using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public class WorkspaceService
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;

    public WorkspaceService()
        : this(PaperbunkrDb.CreateContext)
    {
    }

    internal WorkspaceService(Func<PaperbunkrDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public IReadOnlyList<Workspace> List(WorkspaceScreen screen)
    {
        using var context = _contextFactory();
        return context.Workspaces
            .Where(w => w.Screen == screen)
            .OrderByDescending(w => w.IsBuiltIn)
            .ThenBy(w => w.SortOrder)
            .ThenBy(w => w.Id)
            .ToList();
    }

    public Workspace Create(WorkspaceScreen screen, string name, string stateJson)
    {
        using var context = _contextFactory();
        int nextOrder = context.Workspaces.Where(w => w.Screen == screen).Select(w => (int?)w.SortOrder).Max() + 1 ?? 0;
        var workspace = new Workspace
        {
            Screen = screen,
            Name = name,
            SortOrder = nextOrder,
            IsBuiltIn = false,
            StateJson = stateJson,
        };
        context.Workspaces.Add(workspace);
        context.SaveChanges();
        return workspace;
    }

    public void UpdateState(int id, string stateJson)
    {
        using var context = _contextFactory();
        var workspace = context.Workspaces.FirstOrDefault(w => w.Id == id);
        if (workspace is null || workspace.IsBuiltIn)
        {
            return;
        }

        workspace.StateJson = stateJson;
        context.SaveChanges();
    }

    public void Rename(int id, string name)
    {
        using var context = _contextFactory();
        var workspace = context.Workspaces.FirstOrDefault(w => w.Id == id);
        if (workspace is null || workspace.IsBuiltIn)
        {
            return;
        }

        workspace.Name = name;
        context.SaveChanges();
    }

    public void Delete(int id)
    {
        using var context = _contextFactory();
        var workspace = context.Workspaces.FirstOrDefault(w => w.Id == id);
        if (workspace is null || workspace.IsBuiltIn)
        {
            return;
        }

        if (workspace.Screen == WorkspaceScreen.Reader)
        {
            var settings = context.GetOrCreateAppSettings();
            if (settings.DefaultReaderProfileId == id)
            {
                settings.DefaultReaderProfileId = null;
            }
        }

        context.Workspaces.Remove(workspace);
        context.SaveChanges();
    }

    public void Reorder(WorkspaceScreen screen, IReadOnlyList<int> orderedIds)
    {
        using var context = _contextFactory();
        var rows = context.Workspaces.Where(w => w.Screen == screen && !w.IsBuiltIn).ToList();
        for (int i = 0; i < orderedIds.Count; i++)
        {
            var row = rows.FirstOrDefault(w => w.Id == orderedIds[i]);
            if (row is not null)
            {
                row.SortOrder = i;
            }
        }

        context.SaveChanges();
    }

    public void EnsureBuiltInsSeeded()
    {
        using var context = _contextFactory();
        var existing = context.Workspaces
            .Where(w => w.IsBuiltIn)
            .Select(w => new { w.Screen, w.Name })
            .ToList();

        bool Missing(WorkspaceScreen screen, string name) =>
            !existing.Any(e => e.Screen == screen && e.Name == name);

        int order;

        var library = new (string Name, LibraryWorkspaceState State)[]
        {
            ("All comics", new LibraryWorkspaceState()),
            ("Currently reading", new LibraryWorkspaceState(
                IssueListSortField: IssueListSortField.Opened,
                IssueListSortDirection: SortDirection.Descending,
                Lens: LibraryLens.Reading)),
            ("Manga", new LibraryWorkspaceState(
                Granularity: LibraryContentGranularity.Series,
                IssueListSortField: IssueListSortField.Series,
                IssueListSortDirection: SortDirection.Ascending,
                ActiveContentType: ContentType.Manga)),
        };

        order = 0;
        foreach (var (name, state) in library)
        {
            string json = WorkspaceStateJson.Serialize(state);
            if (Missing(WorkspaceScreen.Library, name))
            {
                context.Workspaces.Add(new Workspace
                {
                    Screen = WorkspaceScreen.Library,
                    Name = name,
                    SortOrder = order,
                    IsBuiltIn = true,
                    StateJson = json,
                });
            }
            else
            {
                var seeded = context.Workspaces.First(w => w.IsBuiltIn && w.Screen == WorkspaceScreen.Library && w.Name == name);
                if (WorkspaceStateJson.DeserializeLibrary(seeded.StateJson) != state)
                {
                    seeded.StateJson = json;
                }
            }

            order++;
        }

        var books = new (string Name, BooksWorkspaceState State)[]
        {
            ("All books", new BooksWorkspaceState()),
            ("Recently added", new BooksWorkspaceState(BooksSortField.RecentlyAdded, SortDirection.Descending, BooksGroupField.None)),
            ("By series", new BooksWorkspaceState(BooksSortField.Title, SortDirection.Ascending, BooksGroupField.Series)),
        };

        order = 0;
        foreach (var (name, state) in books)
        {
            if (Missing(WorkspaceScreen.Books, name))
            {
                context.Workspaces.Add(new Workspace
                {
                    Screen = WorkspaceScreen.Books,
                    Name = name,
                    SortOrder = order,
                    IsBuiltIn = true,
                    StateJson = WorkspaceStateJson.Serialize(state),
                });
            }

            order++;
        }

        var reader = new (string Name, ReaderProfileState State)[]
        {
            ("Manga night", new ReaderProfileState(
                ImageBackgroundMode: ImageBackgroundMode.Color,
                BackgroundColor: "#0E0E12",
                Brightness: -8,
                PageTransitionStyle: PageTransitionStyle.None,
                PageMarginEnabled: false)),
            ("Webtoon", new ReaderProfileState(
                FitMode: ImageFitMode.FitWidth,
                PageLayoutMode: PageLayoutMode.Single,
                PageMarginEnabled: false,
                PageTransitionStyle: PageTransitionStyle.None,
                ReaderAutoHideChrome: true)),
            ("Tablet", new ReaderProfileState(
                FitMode: ImageFitMode.Fit,
                PageLayoutMode: PageLayoutMode.Single,
                ReaderAutoHideChrome: false,
                ReaderChromeHoverMode: ReaderChromeHoverMode.Ambient,
                PagedTapZoneLayout: TapZoneLayout.Kindlish,
                ContinuousTapZoneLayout: TapZoneLayout.Disabled)),
        };

        order = 0;
        foreach (var (name, state) in reader)
        {
            if (Missing(WorkspaceScreen.Reader, name))
            {
                context.Workspaces.Add(new Workspace
                {
                    Screen = WorkspaceScreen.Reader,
                    Name = name,
                    SortOrder = order,
                    IsBuiltIn = true,
                    StateJson = ReaderProfileStateJson.Serialize(state),
                });
            }

            order++;
        }

        context.SaveChanges();
    }
}
