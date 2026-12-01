using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class IssueListScreenViewModel : ViewModelBase
{
    private readonly Action<int> _goReaderForIssue;
    private readonly Func<int, bool> _isSelected;
    private List<Issue> _sourceIssues = new();
    private IReadOnlyList<VirtualTagDefinition> _availableVirtualTagDefinitions = new List<VirtualTagDefinition>();

    public IssueListScreenViewModel(Action<int> goReaderForIssue, Func<int, bool>? isSelected = null)
    {
        _goReaderForIssue = goReaderForIssue;
        _isSelected = isSelected ?? (_ => false);
        Rows = new BulkObservableCollection<IssueListRow>();
        Groups = new BulkObservableCollection<IssueListRowGroup>();
        FlatRows = new BulkObservableCollection<object>();
    }

    public BulkObservableCollection<IssueListRow> Rows { get; }
    public BulkObservableCollection<IssueListRowGroup> Groups { get; }

    public BulkObservableCollection<object> FlatRows { get; }

    public bool AutoRender { get; set; } = true;

    public static IReadOnlyList<IssueListSortFieldDescriptor> SortFieldOptions => IssueListFieldCatalog.SortFields.Values.ToList();
    public static IReadOnlyList<IssueListGroupFieldDescriptor> GroupFieldOptions => IssueListFieldCatalog.GroupFields.Values.ToList();

    public IReadOnlyList<VirtualTagOption> AvailableVirtualTags =>
        _availableVirtualTagDefinitions.Select(t => new VirtualTagOption(t.Id, t.Name)).ToList();

    public bool HasVirtualTags => _availableVirtualTagDefinitions.Count > 0;

    internal IReadOnlyList<VirtualTagDefinition> VirtualTagDefinitions => _availableVirtualTagDefinitions;

    [ObservableProperty]
    private IssueListSortField _sortField = IssueListSortField.Added;

    [ObservableProperty]
    private SortDirection _sortDirection = SortDirection.Descending;

    [ObservableProperty]
    private IssueListGroupField _groupField = IssueListGroupField.None;

    [ObservableProperty]
    private int? _sortVirtualTagId;

    [ObservableProperty]
    private int? _groupVirtualTagId;

    public bool IsGrouped => GroupField != IssueListGroupField.None;

    private VirtualTagDefinition? ResolveVirtualTag(int? id) =>
        id is int tagId ? _availableVirtualTagDefinitions.FirstOrDefault(t => t.Id == tagId) : null;

    public string SortFieldLabel =>
        SortField == IssueListSortField.VirtualTag
            ? ResolveVirtualTag(SortVirtualTagId)?.Name ?? "Virtual Tag"
            : IssueListFieldCatalog.SortFields.TryGetValue(SortField, out var d) ? d.DisplayName : SortField.ToString();

    public string GroupFieldLabel =>
        GroupField == IssueListGroupField.None ? "None"
        : GroupField == IssueListGroupField.VirtualTag ? ResolveVirtualTag(GroupVirtualTagId)?.Name ?? "Virtual Tag"
        : IssueListFieldCatalog.GroupFields[GroupField].DisplayName;

    public int? ActiveVirtualTagSortId => SortField == IssueListSortField.VirtualTag ? SortVirtualTagId : null;

    public int? ActiveVirtualTagGroupId => GroupField == IssueListGroupField.VirtualTag ? GroupVirtualTagId : null;

    public string SortLabelWithDirection => SortFieldLabel + (SortDirection == SortDirection.Ascending ? " ↑" : " ↓");

    public bool HasAnyResults => Rows.Count > 0 || Groups.Count > 0;

    public void SetRows(IEnumerable<Issue> issues)
    {
        _sourceIssues = issues.Where(i => i.Series != null).ToList();
        Render();
    }

    public void SetVirtualTags(IReadOnlyList<VirtualTagDefinition> tags)
    {
        _availableVirtualTagDefinitions = tags;
        OnPropertyChanged(nameof(AvailableVirtualTags));
        OnPropertyChanged(nameof(HasVirtualTags));
        Reload();
    }

    public void ConfigureSortGroup(IssueListSortField sortField, SortDirection sortDirection, IssueListGroupField groupField)
    {
        _suppressRender = true;
        try
        {
            SortField = sortField;
            SortDirection = sortDirection;
            GroupField = groupField;
        }
        finally
        {
            _suppressRender = false;
        }
    }

    private bool _suppressRender;

    private void Render()
    {
        if (_suppressRender || !AutoRender)
        {
            return;
        }

        var spec = CaptureSortGroupSpec();
        var rows = spec.SortRows(_sourceIssues.Select(ToRow).ToList());
        if (spec.IsGrouped)
        {
            ApplyPrecomputed(Array.Empty<IssueListRow>(), spec.GroupRows(rows), isGrouped: true);
        }
        else
        {
            ApplyPrecomputed(rows, Array.Empty<ViewGroup<IssueListRow>>(), isGrouped: false);
        }
    }

    public void ApplyPrecomputed(IReadOnlyList<IssueListRow> rows, IReadOnlyList<ViewGroup<IssueListRow>> groups, bool isGrouped)
    {
        var flat = new List<object>();
        if (isGrouped)
        {
            var models = new List<IssueListRowGroup>(groups.Count);
            foreach (var group in groups)
            {
                models.Add(new IssueListRowGroup { Header = group.Header, Items = new ObservableCollection<IssueListRow>(group.Items) });
                flat.Add(new GridSectionHeader(group.Header, group.Items.Count));
                foreach (var row in group.Items)
                {
                    flat.Add(row);
                }
            }

            Rows.ReplaceAll(Array.Empty<IssueListRow>());
            Groups.ReplaceAll(models);
        }
        else
        {
            flat.Capacity = rows.Count;
            foreach (var row in rows)
            {
                flat.Add(row);
            }

            Rows.ReplaceAll(rows);
            Groups.ReplaceAll(Array.Empty<IssueListRowGroup>());
        }

        FlatRows.ReplaceAll(flat);
        OnPropertyChanged(nameof(HasAnyResults));
    }

    public IssueListSortGroupSpec CaptureSortGroupSpec()
    {
        var cardSort = IssueListFieldCatalog.SortFields.TryGetValue(SortField, out var found)
            ? found
            : IssueListFieldCatalog.SortFields[IssueListSortField.Series];
        IssueListFieldCatalog.GroupFields.TryGetValue(GroupField, out var cardGroup);

        return new IssueListSortGroupSpec(
            ResolveSortDescriptor(),
            ResolveGroupDescriptor(),
            cardSort,
            cardGroup,
            SortDirection,
            IsGrouped);
    }

    private IssueListRow ToRow(Issue issue) => IssueListRow.FromIssue(issue, issue.Series!, _isSelected, _availableVirtualTagDefinitions);

    private IssueListSortFieldDescriptor ResolveSortDescriptor()
    {
        if (SortField == IssueListSortField.VirtualTag)
        {
            var tag = ResolveVirtualTag(SortVirtualTagId);
            if (tag is not null)
            {
                return IssueListFieldCatalog.BuildVirtualTagSortDescriptor(tag);
            }
        }
        else if (IssueListFieldCatalog.SortFields.TryGetValue(SortField, out var found))
        {
            return found;
        }

        return IssueListFieldCatalog.SortFields[IssueListSortField.Added];
    }

    private IssueListGroupFieldDescriptor? ResolveGroupDescriptor()
    {
        if (GroupField == IssueListGroupField.VirtualTag)
        {
            var tag = ResolveVirtualTag(GroupVirtualTagId);
            return tag is not null ? IssueListFieldCatalog.BuildVirtualTagGroupDescriptor(tag) : null;
        }

        return IssueListFieldCatalog.GroupFields.TryGetValue(GroupField, out var descriptor) ? descriptor : null;
    }

    partial void OnSortFieldChanged(IssueListSortField value)
    {
        OnPropertyChanged(nameof(SortFieldLabel));
        OnPropertyChanged(nameof(SortLabelWithDirection));
        OnPropertyChanged(nameof(ActiveVirtualTagSortId));
        Reload();
    }

    partial void OnSortDirectionChanged(SortDirection value)
    {
        OnPropertyChanged(nameof(SortLabelWithDirection));
        Reload();
    }

    partial void OnGroupFieldChanged(IssueListGroupField value)
    {
        OnPropertyChanged(nameof(IsGrouped));
        OnPropertyChanged(nameof(GroupFieldLabel));
        OnPropertyChanged(nameof(ActiveVirtualTagGroupId));
        Reload();
    }

    partial void OnSortVirtualTagIdChanged(int? value)
    {
        OnPropertyChanged(nameof(SortFieldLabel));
        OnPropertyChanged(nameof(SortLabelWithDirection));
        OnPropertyChanged(nameof(ActiveVirtualTagSortId));
        Reload();
    }

    partial void OnGroupVirtualTagIdChanged(int? value)
    {
        OnPropertyChanged(nameof(GroupFieldLabel));
        OnPropertyChanged(nameof(ActiveVirtualTagGroupId));
        Reload();
    }

    private void Reload() => Render();

    [RelayCommand]
    private void ToggleSortDirection() =>
        SortDirection = SortDirection == SortDirection.Ascending ? SortDirection.Descending : SortDirection.Ascending;

    [RelayCommand]
    private void SetSortField(IssueListSortField field) => SortField = field;

    [RelayCommand]
    private void SetGroupField(IssueListGroupField field) => GroupField = field;

    [RelayCommand]
    private void SetVirtualTagSortField(VirtualTagOption tag)
    {
        _suppressRender = true;
        try
        {
            SortVirtualTagId = tag.Id;
            SortField = IssueListSortField.VirtualTag;
        }
        finally
        {
            _suppressRender = false;
        }

        OnPropertyChanged(nameof(SortFieldLabel));
        OnPropertyChanged(nameof(SortLabelWithDirection));
        Reload();
    }

    [RelayCommand]
    private void SetVirtualTagGroupField(VirtualTagOption tag)
    {
        _suppressRender = true;
        try
        {
            GroupVirtualTagId = tag.Id;
            GroupField = IssueListGroupField.VirtualTag;
        }
        finally
        {
            _suppressRender = false;
        }

        OnPropertyChanged(nameof(IsGrouped));
        OnPropertyChanged(nameof(GroupFieldLabel));
        Reload();
    }

    [RelayCommand]
    private void OpenIssue(IssueListRow? row)
    {
        if (row is not null)
        {
            _goReaderForIssue(row.Id);
        }
    }
}
