using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class SmartScreenViewModel
{
    private readonly Dictionary<int, SmartList> _drafts = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveList), nameof(ShowDraftBar), nameof(ShowSelectionBar))]
    private bool _isDirty;

    public bool ShowDraftBar => IsDirty && !IsWallOpen && SelectedCount == 0;

    [ObservableProperty]
    private bool _isRenaming;

    [ObservableProperty]
    private string _renameText = string.Empty;

    public bool IsPinned => _stored.FirstOrDefault(s => s.Id == _activeSmartListId)?.IsPinned == true && !IsPluginList;

    private void OnRulesEdited()
    {
        UpdateDirty();
        RefreshResults(listChanged: false);
        SyncActiveSummary();
    }

    private void UpdateDirty()
    {
        if (_workingList is null)
        {
            IsDirty = false;
            return;
        }

        var stored = _stored.FirstOrDefault(s => s.Id == _workingList.Id);
        bool dirty = stored is not null && !stored.IsSystem && Signature(stored) != Signature(_workingList);
        if (dirty)
        {
            _drafts[_workingList.Id] = _workingList;
        }
        else
        {
            _drafts.Remove(_workingList.Id);
        }

        IsDirty = dirty;
    }

    private void SyncActiveSummary()
    {
        if (ActiveSummary is { } summary && _workingList is not null)
        {
            summary.MatchCount = MatchCount;
            summary.IsDirty = IsDirty;
            summary.Name = _workingList.Name;
        }
    }

    private static string Signature(SmartList list)
    {
        var text = new StringBuilder(list.Name);
        Append(text, list.RootGroup);
        return text.ToString();
    }

    private static void Append(StringBuilder text, SmartListConditionGroup group)
    {
        text.Append('(').Append((int)group.Mode);
        foreach (var c in group.Conditions.OrderBy(c => c.SortOrder))
        {
            text.Append('[').Append((int)c.Field).Append('|').Append((int)c.Operator).Append('|').Append(c.Not).Append('|').Append(c.IgnoreCase)
                .Append('|').Append(c.Value).Append('|').Append(c.Value2).Append('|').Append(c.CustomValueName).Append('|').Append(c.VirtualTagId)
                .Append('|').Append(c.SearchMode).Append(']');
        }

        foreach (var child in group.ChildGroups.OrderBy(g => g.SortOrder))
        {
            Append(text, child);
        }

        text.Append(')');
    }

    private static SmartList Copy(SmartList source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        IsSystem = source.IsSystem,
        IsPinned = source.IsPinned,
        SortOrder = source.SortOrder,
        TargetKind = source.TargetKind,
        RootGroup = CloneGroup(source.RootGroup),
    };

    private static SmartListConditionGroup CloneGroup(SmartListConditionGroup source)
    {
        var copy = new SmartListConditionGroup { Mode = source.Mode, SortOrder = source.SortOrder };

        int order = 0;
        foreach (var condition in source.Conditions.OrderBy(c => c.SortOrder))
        {
            copy.Conditions.Add(new SmartListCondition
            {
                Field = condition.Field,
                Operator = condition.Operator,
                Not = condition.Not,
                IgnoreCase = condition.IgnoreCase,
                Value = condition.Value,
                Value2 = condition.Value2,
                CustomValueName = condition.CustomValueName,
                VirtualTagId = condition.VirtualTagId,
                SearchMode = condition.SearchMode,
                SortOrder = order++,
            });
        }

        order = 0;
        foreach (var child in source.ChildGroups.OrderBy(g => g.SortOrder))
        {
            var childCopy = CloneGroup(child);
            childCopy.SortOrder = order++;
            copy.ChildGroups.Add(childCopy);
        }

        return copy;
    }

    [RelayCommand]
    private void BeginRename()
    {
        if (!CanEditRules)
        {
            if (IsReadOnly && !IsPluginList)
            {
                Notify("Built-in lists keep their names", "Copy the list to rename it.");
            }

            return;
        }

        RenameText = ListName;
        IsRenaming = true;
    }

    [RelayCommand]
    private void CommitRename()
    {
        if (!IsRenaming)
        {
            return;
        }

        IsRenaming = false;
        string name = RenameText.Trim();
        if (name.Length == 0 || _workingList is null)
        {
            return;
        }

        _workingList.Name = name;
        ListName = name;
        UpdateDirty();
        SyncActiveSummary();
    }

    [RelayCommand]
    private void CancelRename() => IsRenaming = false;

    [RelayCommand]
    private void Save()
    {
        if (_workingList is null || IsReadOnly)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var existing = SmartListTreeLoader.LoadWithTree(context, _workingList.Id);
        if (existing is null)
        {
            return;
        }

        existing.Name = _workingList.Name;

        var root = existing.RootGroup;
        root.Mode = _workingList.RootGroup.Mode;
        context.SmartListConditions.RemoveRange(root.Conditions.ToList());
        context.SmartListConditionGroups.RemoveRange(root.ChildGroups.ToList());
        context.SaveChanges();

        var rebuilt = CloneGroup(_workingList.RootGroup);
        root.Conditions.AddRange(rebuilt.Conditions);
        root.ChildGroups.AddRange(rebuilt.ChildGroups);
        context.SaveChanges();

        _drafts.Remove(existing.Id);
        LoadSmartList(existing.Id);
        Notify("Saved", $"“{existing.Name}” is saved.");
    }

    [RelayCommand]
    private void Discard()
    {
        if (_activeSmartListId is int id)
        {
            _drafts.Remove(id);
            IsDirty = false;
            LoadSmartList(id);
        }
    }

    [RelayCommand]
    private void SaveAsNew()
    {
        if (_workingList is null)
        {
            return;
        }

        int original = _workingList.Id;
        var source = _workingList;
        string name = source.Name == _stored.FirstOrDefault(s => s.Id == original)?.Name ? $"{source.Name} Copy" : source.Name;
        int created = Add(name, source.TargetKind, CloneGroup(source.RootGroup));
        _drafts.Remove(original);
        LoadSmartList(created);
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (_workingList is null)
        {
            return;
        }

        LoadSmartList(Add($"{_workingList.Name} Copy", _workingList.TargetKind, CloneGroup(_workingList.RootGroup)));
    }

    private static int Add(string name, SmartListTargetKind kind, SmartListConditionGroup root)
    {
        using var context = PaperbunkrDb.CreateContext();
        var list = new SmartList
        {
            Name = name,
            IsSystem = false,
            TargetKind = kind,
            SortOrder = context.SmartLists.Count(),
            RootGroup = root,
        };
        context.SmartLists.Add(list);
        context.SaveChanges();
        return list.Id;
    }

    [RelayCommand]
    private void TogglePin()
    {
        if (_activeSmartListId is not int id || IsPluginList)
        {
            return;
        }

        using (var context = PaperbunkrDb.CreateContext())
        {
            var list = context.SmartLists.Find(id);
            if (list is null)
            {
                return;
            }

            list.IsPinned = !list.IsPinned;
            context.SaveChanges();
            if (_stored.FirstOrDefault(s => s.Id == id) is { } stored)
            {
                stored.IsPinned = list.IsPinned;
            }
        }

        RebuildSummaries();
        OnPropertyChanged(nameof(IsPinned));
    }

    private sealed record DeletedList(SmartList List, IReadOnlyList<int> IssueCollections, IReadOnlyList<int> SeriesCollections, IReadOnlyList<int> NovelCollections);

    [RelayCommand]
    private void DeleteList()
    {
        if (!CanDeleteList || _workingList is null)
        {
            return;
        }

        int id = _workingList.Id;
        DeletedList deleted;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var tree = SmartListTreeLoader.LoadWithTree(context, id);
            if (tree is null || tree.IsSystem)
            {
                return;
            }

            deleted = new DeletedList(
                Copy(tree),
                context.Collections.Where(c => c.IssueSmartListId == id).Select(c => c.Id).ToList(),
                context.Collections.Where(c => c.SeriesSmartListId == id).Select(c => c.Id).ToList(),
                context.Collections.Where(c => c.NovelSmartListId == id).Select(c => c.Id).ToList());

            context.SmartLists.Remove(tree);
            context.SaveChanges();
        }

        int position = RailLists.ToList().FindIndex(s => s.Id == id);
        var neighbour = RailLists.Where(s => s.Id != id && s.Id > 0).ElementAtOrDefault(Math.Max(0, position - 1))
            ?? RailLists.FirstOrDefault(s => s.Id != id && s.Id > 0);
        _drafts.Remove(id);
        _activeSmartListId = neighbour?.Id;
        _workingList = null;
        IsDirty = false;
        EnsureListLoaded();
        OfferUndo("Deleted", $"“{deleted.List.Name}” was deleted.", () => Restore(deleted));
    }

    private void Restore(DeletedList deleted)
    {
        int restored;
        using (var context = PaperbunkrDb.CreateContext())
        {
            var list = Copy(deleted.List);
            if (context.SmartLists.Any(s => s.Id == list.Id))
            {
                list.Id = 0;
            }

            context.SmartLists.Add(list);
            context.SaveChanges();
            restored = list.Id;

            foreach (var collection in context.Collections.Where(c => deleted.IssueCollections.Contains(c.Id)))
            {
                collection.IssueSmartListId = restored;
            }

            foreach (var collection in context.Collections.Where(c => deleted.SeriesCollections.Contains(c.Id)))
            {
                collection.SeriesSmartListId = restored;
            }

            foreach (var collection in context.Collections.Where(c => deleted.NovelCollections.Contains(c.Id)))
            {
                collection.NovelSmartListId = restored;
            }

            context.SaveChanges();
        }

        LoadSmartList(restored);
    }

    private void Notify(string title, string message) => ShowToast?.Invoke(new ToastRequest(title, message) { Expires = true });

    private void OfferUndo(string title, string message, Action undo)
    {
        if (ShowToast is null)
        {
            return;
        }

        ToastRequest? request = null;
        var command = new RelayCommand(() =>
        {
            undo();
            if (request is not null)
            {
                CloseToast?.Invoke(request);
            }
        });
        request = new ToastRequest(title, message, ToastSeverity.Success, [new ToastAction("Undo", command)]) { Expires = true };
        ShowToast(request);
    }

    private void ChangeWithUndo(string title, Action change)
    {
        if (!CanEditRules || _workingList is null)
        {
            return;
        }

        int id = _workingList.Id;
        var before = CloneGroup(_workingList.RootGroup);
        change();
        OfferUndo(title, "The rules changed.", () =>
        {
            if (_workingList?.Id != id)
            {
                return;
            }

            _workingList.RootGroup = before;
            BuildRootGroup();
            OnRulesEdited();
        });
    }

    [RelayCommand]
    private void RemoveRule(SmartListConditionViewModel? rule)
    {
        if (rule is not null)
        {
            Dispatcher.UIThread.Post(() => ChangeWithUndo("Rule removed", () => rule.RemoveCommand.Execute(null)));
        }
    }

    [RelayCommand]
    private void RemoveRuleGroup(SmartListGroupViewModel? group)
    {
        if (group is not null)
        {
            Dispatcher.UIThread.Post(() => ChangeWithUndo("Group removed", () => group.RemoveCommand.Execute(null)));
        }
    }

    [RelayCommand]
    private void AddCondition()
    {
        if (IsReadOnly || RootGroup is null)
        {
            return;
        }

        RootGroup.AddConditionCommand.Execute(null);
    }

    [RelayCommand]
    private async Task ImportComicRackList()
    {
        if (_filePicker is null)
        {
            return;
        }

        string? path = await _filePicker.PickOpenFileAsync("Import ComicRack Smart List", "cbl", "ComicRack list (.cbl)");
        if (path is null)
        {
            return;
        }

        var notes = new List<string>();
        int? importedId = null;
        try
        {
            switch (Paperbunkr.Data.ReadingLists.CblFile.Detect(path))
            {
                case Paperbunkr.Data.ReadingLists.CblFileKind.SmartList:
                    using (var context = PaperbunkrDb.CreateContext())
                    {
                        var result = Paperbunkr.Data.SmartLists.CeImport.SmartListFileImporter.Import(context, path);
                        notes.AddRange(result.Warnings.Select(w => w.ToString()));
                        if (result.RefusedReason is not null)
                        {
                            notes.Add(result.RefusedReason);
                        }

                        importedId = result.List?.Id;
                    }

                    break;
                case Paperbunkr.Data.ReadingLists.CblFileKind.ReadingList:
                    notes.Add($"'{System.IO.Path.GetFileName(path)}' is a reading list, not a smart list. Import it from the Reading screen.");
                    break;
                default:
                    notes.Add($"'{System.IO.Path.GetFileName(path)}' is not a ComicRack list.");
                    break;
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            notes.Add($"Couldn't read '{System.IO.Path.GetFileName(path)}': {ex.Message}");
        }

        if (importedId is int id)
        {
            IsWallOpen = false;
            LoadSmartList(id);
        }

        CeImportAlerts.RaiseIfAny(_activity, notes, "smart list");
    }

    [RelayCommand]
    private void CreateNew() => CreateNewList(SmartListTargetKind.Issue);

    [RelayCommand]
    private void CreateNewSeriesList() => CreateNewList(SmartListTargetKind.Series);

    [RelayCommand]
    private void CreateNewNovelList() => CreateNewList(SmartListTargetKind.Novel);

    private void CreateNewList(SmartListTargetKind kind)
    {
        string name = kind switch
        {
            SmartListTargetKind.Series => "New Series Smart List",
            SmartListTargetKind.Novel => "New Novel Smart List",
            _ => "New Smart List",
        };
        IsWallOpen = false;
        LoadSmartList(Add(name, kind, new SmartListConditionGroup { Mode = SmartListGroupMode.And }));
        IsRulesOpen = true;
    }

    private SmartTemplateGalleryViewModel? _gallery;

    public SmartTemplateGalleryViewModel Gallery => _gallery ??= new SmartTemplateGalleryViewModel(CreateFromGallery, PreviewTemplate)
    {
        ImportRequested = () => ImportComicRackListCommand.Execute(null),
    };

    [RelayCommand]
    private void OpenGallery() => Gallery.Open(KindFilter ?? SmartListTargetKind.Issue);

    [RelayCommand]
    private void OpenSeriesGallery() => Gallery.Open(SmartListTargetKind.Series);

    [RelayCommand]
    private void OpenNovelGallery() => Gallery.Open(SmartListTargetKind.Novel);

    private (int Count, IReadOnlyList<SmartResultCard> Covers) PreviewTemplate(SmartListTargetKind kind, SmartListTemplate? template)
    {
        var root = template is null
            ? new SmartListConditionGroup { Mode = SmartListGroupMode.And }
            : SmartListTemplateCatalog.Instantiate(template).RootGroup;
        var ids = _matcher.Ids(kind, root);
        return (ids.Count, SortIds(kind, ids, DefaultSort(kind)).Take(3).ToList());
    }

    private void CreateFromGallery(SmartListTargetKind kind, SmartListTemplate? template)
    {
        if (template is null)
        {
            CreateNewList(kind);
            return;
        }

        var list = SmartListTemplateCatalog.Instantiate(template);
        IsWallOpen = false;
        LoadSmartList(Add(list.Name, list.TargetKind, list.RootGroup));
    }
}
