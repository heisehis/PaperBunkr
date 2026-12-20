using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class ReadingListPropertiesScreenViewModel : ViewModelBase
{
    private readonly Action _goBack;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private int? _readingListId;

    private string? _pendingCoverImagePath;

    public ReadingListPropertiesScreenViewModel(Action goBack) : this(goBack, PaperbunkrDb.CreateContext)
    {
    }

    internal ReadingListPropertiesScreenViewModel(Action goBack, Func<PaperbunkrDbContext> contextFactory)
    {
        _goBack = goBack;
        _contextFactory = contextFactory;
    }

    public static string[] TypeOptions { get; } = Enum.GetNames<ReadingListType>();

    [ObservableProperty]
    private string _headerLabel = string.Empty;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _typeText = string.Empty;

    [ObservableProperty]
    private string _source = string.Empty;

    [ObservableProperty]
    private string _arcId = string.Empty;

    [ObservableProperty]
    private string _arcName = string.Empty;

    [ObservableProperty]
    private string _coverImageUrl = string.Empty;

    [ObservableProperty]
    private Bitmap? _coverPreview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHeaderBackdrop))]
    private Bitmap? _headerBackdrop;

    public bool HasHeaderBackdrop => HeaderBackdrop is not null;

    [ObservableProperty]
    private string _tagsText = string.Empty;

    public ObservableCollection<TagEditRowViewModel> TagRows { get; } = new();

    public ObservableCollection<CoverPickerCandidate> ListCoverCandidates { get; } = new();

    public bool HasListCoverCandidates => ListCoverCandidates.Count > 0;

    public void Load(int readingListId)
    {
        _readingListId = readingListId;
        _pendingCoverImagePath = null;

        using var context = _contextFactory();
        var list = context.ReadingLists.Include(r => r.Tags).FirstOrDefault(r => r.Id == readingListId);
        if (list is null)
        {
            return;
        }

        HeaderLabel = list.Name;
        HeaderBackdrop = ReadingListPageViewModel.CachedBackdrop(readingListId);
        Name = list.Name;
        Description = list.Description ?? string.Empty;
        TypeText = list.Type.ToString();
        Source = list.Source ?? string.Empty;
        ArcId = list.ArcId ?? string.Empty;
        ArcName = list.ArcName ?? string.Empty;
        CoverImageUrl = list.CoverImageUrl ?? string.Empty;
        CoverPreview = ArcCoverImageCache.Get(readingListId);

        TagsText = list.JoinedTags() ?? string.Empty;
        TagRows.Clear();
        foreach (var tag in list.Tags.Where(t => t.Origin == ReadingListTagOrigin.User).OrderBy(t => t.Value, StringComparer.OrdinalIgnoreCase))
        {
            TagRows.Add(new TagEditRowViewModel(tag.Value, tag.Category, tag.Weight));
        }

        ListCoverCandidates.Clear();
        var itemIssueIds = context.ReadingListItems
            .Where(ri => ri.ReadingListId == readingListId)
            .OrderBy(ri => ri.SortOrder)
            .Select(ri => ri.IssueId)
            .ToList();
        foreach (var (issueId, position) in itemIssueIds.Select((id, index) => (id, index + 1)))
        {
            if (CoverThumbnailService.GetEffectiveCoverPath(issueId) is null)
            {
                continue;
            }

            var issue = context.Issues.Include(i => i.Series).FirstOrDefault(i => i.Id == issueId);
            if (issue is null)
            {
                continue;
            }

            ListCoverCandidates.Add(new CoverPickerCandidate(issueId, $"{issue.Series?.Name ?? "Unknown"} #{issue.EffectiveNumber()}") { Number = position });
        }

        OnPropertyChanged(nameof(HasListCoverCandidates));
        _removedTags.Clear();
        if (CoverPreview is null && ListCoverCandidates.Count > 0 && CoverThumbnailService.GetEffectiveCoverPath(ListCoverCandidates[0].IssueId) is { } first)
        {
            try
            {
                CoverPreview = new Bitmap(first);
                MarkCurrentCover(ListCoverCandidates[0].IssueId);
            }
            catch (Exception)
            {
                CoverPreview = null;
            }
        }
    }

    [RelayCommand]
    private async Task ChangeCoverAsync()
    {
        string? path = await new FilePickerService().PickImageFileAsync("Choose Cover Image");
        if (path is null)
        {
            return;
        }

        try
        {
            _pendingCoverImagePath = path;
            CoverPreview = new Bitmap(path);
        }
        catch
        {
            _pendingCoverImagePath = null;
        }
    }

    [RelayCommand]
    private void SetType(string? typeName)
    {
        if (typeName is not null && Enum.IsDefined(typeof(ReadingListType), typeName))
        {
            TypeText = typeName;
        }
    }

    public bool IsTypeUser => TypeText == nameof(ReadingListType.User);
    public bool IsTypeCommunity => TypeText == nameof(ReadingListType.Community);
    public bool IsTypeEvent => TypeText == nameof(ReadingListType.Event);
    public bool IsTypeChronological => TypeText == nameof(ReadingListType.Chronological);
    public bool IsTypeOther => !(IsTypeUser || IsTypeCommunity || IsTypeEvent || IsTypeChronological);

    public string OtherTypeText
    {
        get => IsTypeOther ? TypeText : string.Empty;
        set
        {
            if (!string.IsNullOrEmpty(value) && Enum.IsDefined(typeof(ReadingListType), value))
            {
                TypeText = value;
            }
        }
    }

    public static string[] OtherTypeOptions { get; } = new[] { nameof(ReadingListType.Official), nameof(ReadingListType.PublicationOrder), nameof(ReadingListType.Recommended) };

    partial void OnTypeTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsTypeUser));
        OnPropertyChanged(nameof(IsTypeCommunity));
        OnPropertyChanged(nameof(IsTypeEvent));
        OnPropertyChanged(nameof(IsTypeChronological));
        OnPropertyChanged(nameof(IsTypeOther));
        OnPropertyChanged(nameof(OtherTypeText));
    }

    private readonly HashSet<string> _removedTags = new(StringComparer.OrdinalIgnoreCase);

    [RelayCommand]
    private void RemoveTag(TagEditRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        TagRows.Remove(row);
        _removedTags.Add(row.Value);
        TagsText = string.Join(", ", TagsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => !string.Equals(t, row.Value, StringComparison.OrdinalIgnoreCase)));
    }

    private void MarkCurrentCover(int? issueId)
    {
        var items = ListCoverCandidates.ToList();
        ListCoverCandidates.Clear();
        foreach (var item in items)
        {
            ListCoverCandidates.Add(item with { IsCurrent = item.IssueId == issueId });
        }
    }

    [RelayCommand]
    private void SelectListCover(CoverPickerCandidate candidate)
    {
        MarkCurrentCover(candidate.IssueId);
        string? path = CoverThumbnailService.GetEffectiveCoverPath(candidate.IssueId);
        if (path is null)
        {
            return;
        }

        try
        {
            _pendingCoverImagePath = path;
            CoverPreview = new Bitmap(path);
        }
        catch
        {
            _pendingCoverImagePath = null;
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (_readingListId is not int readingListId)
        {
            return;
        }

        using var context = _contextFactory();
        var list = context.ReadingLists.Include(r => r.Tags).FirstOrDefault(r => r.Id == readingListId);
        if (list is null)
        {
            _goBack();
            return;
        }

        list.Name = Name;
        list.Description = NullIfEmpty(Description);
        list.Type = Enum.Parse<ReadingListType>(TypeText);
        list.Source = NullIfEmpty(Source);
        list.ArcId = NullIfEmpty(ArcId);
        list.ArcName = NullIfEmpty(ArcName);

        bool coverUrlChanged = !string.Equals(list.CoverImageUrl ?? string.Empty, CoverImageUrl, StringComparison.Ordinal);
        list.CoverImageUrl = NullIfEmpty(CoverImageUrl);

        list.Tags.RemoveAll(t => t.Origin == ReadingListTagOrigin.User && _removedTags.Contains(t.Value));
        list.MergeFrom(new[] { NullIfEmpty(TagsText) });
        ApplyTagRows(list, TagRows);

        list.UpdatedAt = DateTime.UtcNow;
        context.SaveChanges();

        if (_pendingCoverImagePath is not null)
        {
            ArcCoverImageCache.TrySetCustomCover(readingListId, _pendingCoverImagePath);
        }
        else if (coverUrlChanged && !string.IsNullOrWhiteSpace(list.CoverImageUrl))
        {
            _ = ArcCoverImageCache.DownloadAndCacheAsync(readingListId, list.CoverImageUrl, default);
        }

        _goBack();
    }

    [RelayCommand]
    private void Cancel() => _goBack();

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static void ApplyTagRows(ReadingList list, IReadOnlyList<TagEditRowViewModel> rows)
    {
        var byValue = list.Tags
            .Where(t => t.Origin == ReadingListTagOrigin.User)
            .GroupBy(t => t.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (byValue.TryGetValue(row.Value, out var tag))
            {
                tag.Category = NullIfEmpty(row.Category);
                tag.Weight = row.Weight;
            }
        }
    }
}
