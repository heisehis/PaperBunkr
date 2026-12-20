using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class MetadataEntityDetailScreenViewModel
{
    public const int RelationshipDisplayPageSize = 48;

    private IReadOnlyList<EntityFact> _relationshipDisplayFacts = Array.Empty<EntityFact>();
    private IReadOnlyList<EntityRelationshipDisplayRow> _relationshipDisplayRows = Array.Empty<EntityRelationshipDisplayRow>();
    private readonly Dictionary<(ComicMetadataEntityKind Kind, string Name), (int Id, string? ImagePath)?> _relationshipLocalLinks = new();
    private int _relationshipDisplayOffset;
    private RelayCommand? _loadMoreRelationshipsCommand;
    private RelayCommand? _previousRelationshipDisplayPageCommand;

    public IReadOnlyList<EntityRelationshipDisplayRow> RelationshipDisplayRows => _relationshipDisplayRows;
    public string RelationshipDisplayHeading => Kind switch
    {
        ComicMetadataEntityKind.Character => "Teams & connections",
        ComicMetadataEntityKind.Team => "Complete roster",
        _ => "Connections",
    };
    public int RelationshipDisplayTotal => _relationshipDisplayFacts.Count;
    public bool HasRelationshipDisplayRows => RelationshipDisplayTotal > 0;
    public bool HasRelationshipDisplayPagination => RelationshipDisplayTotal > RelationshipDisplayPageSize;
    public bool HasPreviousRelationshipDisplayPage => _relationshipDisplayOffset > 0;
    public bool HasMoreRelationshipDisplayRows => _relationshipDisplayOffset + RelationshipDisplayRows.Count < RelationshipDisplayTotal;
    public string RelationshipDisplayRange => HasRelationshipDisplayRows
        ? $"Showing {_relationshipDisplayOffset + 1:N0}–{_relationshipDisplayOffset + RelationshipDisplayRows.Count:N0} of {RelationshipDisplayTotal:N0} relationships"
        : string.Empty;

    public ICommand LoadMoreRelationshipsCommand => _loadMoreRelationshipsCommand ??= new RelayCommand(
        () => Dispatcher.UIThread.Post(() => MoveRelationshipDisplayPage(1)), () => HasMoreRelationshipDisplayRows);

    public ICommand PreviousRelationshipDisplayPageCommand => _previousRelationshipDisplayPageCommand ??= new RelayCommand(
        () => Dispatcher.UIThread.Post(() => MoveRelationshipDisplayPage(-1)), () => HasPreviousRelationshipDisplayPage);

    public void RefreshRelationshipDisplay()
    {
        _relationshipDisplayFacts = EntityProfileFactResolver.Resolve(Kind, _facts).Where(IsConnectionFact).ToList();
        _relationshipDisplayOffset = 0;
        _relationshipLocalLinks.Clear();
        foreach (var link in _linked) _relationshipLocalLinks[link.Key] = link.Value;
        RebuildRelationshipDisplayPage();
    }

    private void MoveRelationshipDisplayPage(int direction)
    {
        if (direction > 0 && !HasMoreRelationshipDisplayRows || direction < 0 && !HasPreviousRelationshipDisplayPage) return;
        _relationshipDisplayOffset = Math.Max(0, _relationshipDisplayOffset + direction * RelationshipDisplayPageSize);
        RebuildRelationshipDisplayPage();
    }

    private void RebuildRelationshipDisplayPage()
    {
        var page = _relationshipDisplayFacts.Skip(_relationshipDisplayOffset).Take(RelationshipDisplayPageSize).ToList();
        ResolveRelationshipLocalLinks(page);
        _relationshipDisplayRows = page.Select(fact =>
        {
            ComicMetadataEntityKind target = FactTarget(fact.FactKind)!.Value;
            _relationshipLocalLinks.TryGetValue((target, fact.Value.ToLowerInvariant()), out var link);
            ICommand? command = link is { } local
                ? new RelayCommand(() => Dispatcher.UIThread.Post(() => OpenEntity?.Invoke(target, local.Id, _continuityId)))
                : null;
            return new EntityRelationshipDisplayRow(fact.Value, RelationshipRole(fact.FactKind),
                long.TryParse(fact.Detail, out _) ? null : fact.Detail,
                FactRow(fact).SourceLabel, target, link?.Id, link?.ImagePath, command);
        }).ToList();

        foreach (string property in new[]
                 {
                     nameof(RelationshipDisplayRows), nameof(RelationshipDisplayHeading), nameof(RelationshipDisplayTotal), nameof(HasRelationshipDisplayRows),
                     nameof(HasRelationshipDisplayPagination), nameof(HasPreviousRelationshipDisplayPage),
                     nameof(HasMoreRelationshipDisplayRows), nameof(RelationshipDisplayRange),
                 })
            OnPropertyChanged(property);
        _loadMoreRelationshipsCommand?.NotifyCanExecuteChanged();
        _previousRelationshipDisplayPageCommand?.NotifyCanExecuteChanged();
    }

    private void ResolveRelationshipLocalLinks(IReadOnlyList<EntityFact> page)
    {
        var unresolved = page.Where(fact => !_relationshipLocalLinks.ContainsKey((FactTarget(fact.FactKind)!.Value, fact.Value.ToLowerInvariant())))
            .GroupBy(fact => FactTarget(fact.FactKind)!.Value).ToList();
        if (unresolved.Count == 0) return;

        using var context = _contexts();
        foreach (var group in unresolved)
        {
            string[] names = group.Select(fact => fact.Value.Trim().ToLowerInvariant()).Distinct().ToArray();
            IEnumerable<(int Id, string Name, string? Custom, string? Url)> matches = group.Key switch
            {
                ComicMetadataEntityKind.Creator => context.Creators.AsNoTracking()
                    .Where(entity => names.Contains(entity.Name.Trim().ToLower()))
                    .Select(entity => new { entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl }).ToList()
                    .Select(entity => (entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl)),
                ComicMetadataEntityKind.Team => context.Teams.AsNoTracking()
                    .Where(entity => names.Contains(entity.Name.Trim().ToLower()))
                    .Select(entity => new { entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl }).ToList()
                    .Select(entity => (entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl)),
                _ => context.Characters.AsNoTracking()
                    .Where(entity => names.Contains(entity.Name.Trim().ToLower()))
                    .Select(entity => new { entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl }).ToList()
                    .Select(entity => (entity.Id, entity.Name, entity.CustomImagePath, entity.ImageUrl)),
            };
            var byName = matches.GroupBy(entity => entity.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(entities => entities.Key, entities => entities.ToList(), StringComparer.OrdinalIgnoreCase);
            foreach (var fact in group)
            {
                var key = (group.Key, fact.Value.ToLowerInvariant());
                if (byName.TryGetValue(fact.Value.Trim(), out var candidates) && candidates.Count == 1)
                {
                    var entity = candidates[0];
                    _relationshipLocalLinks[key] = (entity.Id, EntityImageResolver.Choose(entity.Name, entity.Custom, entity.Url, null).Path);
                }
                else _relationshipLocalLinks[key] = null;
            }
        }
    }

    private static string RelationshipRole(EntityFactKind kind) => kind switch
    {
        EntityFactKind.Team => "Team",
        EntityFactKind.Member => "Member",
        EntityFactKind.Creator => "Created by",
        EntityFactKind.Ally => "Ally",
        EntityFactKind.Enemy => "Enemy",
        _ => FactLabel(kind),
    };
}

public sealed record EntityRelationshipDisplayRow(string Name, string Role, string? Detail, string SourceLabel,
    ComicMetadataEntityKind Kind, int? LocalId, string? ImagePath, ICommand? OpenCommand)
{
    public string Initials => EntityImageResolver.Initials(Name);
    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath);
    public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);
    public bool HasLocalProfile => LocalId is not null;
    public bool IsVerseDb => SourceLabel == "VerseDB";
    public bool IsMetron => SourceLabel == "Metron";
    public bool IsComicVine => SourceLabel == "ComicVine";
    public bool IsLocal => SourceLabel == "Local";
    public string DisplaySourceLabel => SourceLabel.ToUpperInvariant();
}
