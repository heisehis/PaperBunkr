using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public static class EntitySectionIds
{
    public const string StoryFacts = "StoryFactsSection";
    public const string ConnectionsFacts = "ConnectionsFactsSection";
    public const string ConnectionsRelated = "ConnectionsRelatedSection";
    public const string CareerFacts = "CareerFactsSection";
    public const string CreatorCreatedCharacters = "CreatorCreatedCharactersSection";
    public const string CreatorCredits = "CreatorVerseDbCreditsSection";
    public const string Appearances = "AppearancesPanel";
    public const string Series = "SeriesPanel";
    public const string Events = "EventsPanel";
    public const string Missing = "MissingPanel";
    public const string Continuities = "ContinuitiesPanel";
    public const string Characters = "CharactersPanel";
    public const string Years = "YearsPanel";
}

public sealed class EntitySectionNavigationRequestedEventArgs(string tabId, string sectionId) : EventArgs
{
    public string TabId { get; } = tabId;
    public string SectionId { get; } = sectionId;
}

public partial class MetadataEntityDetailScreenViewModel
{
    private readonly Dictionary<string, EntityPageTab> _tabById = new();

    public event EventHandler<EntitySectionNavigationRequestedEventArgs>? SectionNavigationRequested;

    [ObservableProperty] private IReadOnlyList<EntityPageTab> _tabs = System.Array.Empty<EntityPageTab>();

    [ObservableProperty] private string _selectedTabId = EntityTabIds.Overview;

    public bool ShowOverviewTab => SelectedTabId == EntityTabIds.Overview;
    public bool ShowAppearancesTab => SelectedTabId is EntityTabIds.Appearances or EntityTabIds.Credits;
    public bool ShowSeriesTab => SelectedTabId == EntityTabIds.Series;
    public bool ShowEventsTab => SelectedTabId == EntityTabIds.Events;
    public bool ShowCareerTab => SelectedTabId == EntityTabIds.Career;
    public bool ShowContinuitiesTab => SelectedTabId == EntityTabIds.Continuities;
    public bool ShowCharactersTab => SelectedTabId == EntityTabIds.Characters;
    public bool ShowConnectionsTab => SelectedTabId == EntityTabIds.Connections;
    public bool ShowMissingTabContent => SelectedTabId == EntityTabIds.Missing;
    public bool ShowYearsTab => SelectedTabId == EntityTabIds.Years;

    partial void OnSelectedTabIdChanged(string value)
    {
        foreach (var tab in _tabById.Values) tab.IsSelected = tab.Id == value;
        foreach (string property in new[] { nameof(ShowOverviewTab), nameof(ShowAppearancesTab), nameof(ShowSeriesTab), nameof(ShowEventsTab), nameof(ShowCareerTab),
            nameof(ShowContinuitiesTab), nameof(ShowCharactersTab), nameof(ShowConnectionsTab), nameof(ShowMissingTabContent), nameof(ShowYearsTab), nameof(ShowCreatorCreditsSection) })
            OnPropertyChanged(property);
        if (_page is not null) EnsureVerseDbRelationsForTab();
    }

    private static readonly EntityPageTab Absent = new("absent", string.Empty, _ => { }) { IsVisible = false };
    private EntityPageTab TabOrAbsent(string id) => _tabById.TryGetValue(id, out var tab) ? tab : Absent;
    public EntityPageTab OverviewTab => TabOrAbsent(EntityTabIds.Overview);
    public EntityPageTab CareerTab => TabOrAbsent(EntityTabIds.Career);
    public EntityPageTab AppearancesTab => TabOrAbsent(EntityTabIds.Appearances);
    public EntityPageTab CreditsTab => TabOrAbsent(EntityTabIds.Credits);
    public EntityPageTab SeriesTab => TabOrAbsent(EntityTabIds.Series);
    public EntityPageTab EventsTab => TabOrAbsent(EntityTabIds.Events);
    public EntityPageTab ContinuitiesTab => TabOrAbsent(EntityTabIds.Continuities);
    public EntityPageTab CharactersTab => TabOrAbsent(EntityTabIds.Characters);
    public EntityPageTab ConnectionsTab => TabOrAbsent(EntityTabIds.Connections);
    public EntityPageTab MissingTab => TabOrAbsent(EntityTabIds.Missing);
    public EntityPageTab YearsTab => TabOrAbsent(EntityTabIds.Years);

    public void SelectTab(string id)
    {
        if (!_tabById.TryGetValue(id, out var tab) || !tab.IsVisible) return;
        if (SelectedTabId != id) SelectedTabId = id;
        else if (_page is not null) EnsureVerseDbRelationsForTab();
    }

    public bool RequestSectionNavigation(string tabId, string sectionId)
    {
        if (string.IsNullOrWhiteSpace(tabId) || string.IsNullOrWhiteSpace(sectionId) || !_tabById.TryGetValue(tabId, out var tab) || !tab.IsVisible) return false;
        SectionNavigationRequested?.Invoke(this, new EntitySectionNavigationRequestedEventArgs(tabId, sectionId));
        return true;
    }

    private string TabLabel(string id) => id switch
    {
        EntityTabIds.Overview => "Story",
        EntityTabIds.Connections => Kind switch { ComicMetadataEntityKind.Location => "Who's been here", ComicMetadataEntityKind.Creator => "Collaborators", _ => "Connections" },
        EntityTabIds.Missing => "Not on shelf",
        EntityTabIds.Years => "By year",
        EntityTabIds.Appearances => "Appearances",
        EntityTabIds.Series => "Series",
        EntityTabIds.Events => "Events",
        EntityTabIds.Career => "Career",
        EntityTabIds.Credits => "Credits",
        EntityTabIds.Continuities => "Continuities",
        EntityTabIds.Characters => "Characters",
        _ => id,
    };

    private void BuildTabs()
    {
        _tabById.Clear();
        var tabs = Profile.TabIds.Select(id => new EntityPageTab(id, TabLabel(id), t => SelectTab(t.Id))).ToList();
        foreach (var tab in tabs) _tabById[tab.Id] = tab;
        Tabs = tabs;
        foreach (string property in new[] { nameof(OverviewTab), nameof(CareerTab), nameof(AppearancesTab), nameof(CreditsTab), nameof(SeriesTab), nameof(EventsTab),
            nameof(ContinuitiesTab), nameof(CharactersTab), nameof(ConnectionsTab), nameof(MissingTab), nameof(YearsTab) })
            OnPropertyChanged(property);
        OnSelectedTabIdChanged(SelectedTabId);
    }

    private void UpdateTabs()
    {
        if (_tabById.Count == 0) BuildTabs();
        foreach (var tab in _tabById.Values)
        {
            (int? count, bool visible) = tab.Id switch
            {
                EntityTabIds.Appearances => ((int?)(_page?.AppearanceCount ?? 0), (_page?.AppearanceCount ?? 0) > 0),
                EntityTabIds.Credits => ((int?)(_page?.AppearanceCount ?? 0), (_page?.AppearanceCount ?? 0) > 0 || IsCreator && (CreatedCharacters.Count > 0 || CanLinkVerseDb || HasVerseDbLink)),
                EntityTabIds.Series => (SeriesCards.Count, SeriesCards.Count > 0 || IsPublisher || (Kind is ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator) && (CanLinkVerseDb || HasVerseDbLink)),
                EntityTabIds.Events => (Events.Count, Events.Count > 0),
                EntityTabIds.Continuities => (Continuities.Count, Continuities.Count > 0),
                EntityTabIds.Characters => (Related.Count, Related.Count > 0 || IsPublisher || IsTeamWithVerseDbRelations),
                EntityTabIds.Connections => ((int?)null, Related.Count > 0 || HasConnectionFacts || IsCharacterOrTeamWithVerseDbRelations),
                EntityTabIds.Missing => (IsCatalogLoading && MissingCount == 0 ? (int?)null : MissingCount, _catalogSupported || _catalog.Count > 0),
                EntityTabIds.Years => ((int?)null, YearChart.HasColumns),
                _ => ((int?)null, true),
            };
            tab.Count = count;
            tab.IsVisible = visible;
        }
        if (!_tabById.TryGetValue(SelectedTabId, out var shown) || !shown.IsVisible) SelectedTabId = Profile.TabIds[0];
        else OnSelectedTabIdChanged(SelectedTabId);
    }

    private bool IsCharacterOrTeamWithVerseDbRelations => (Kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team) && (CanLinkVerseDb || HasVerseDbLink);
    private bool IsTeamWithVerseDbRelations => Kind == ComicMetadataEntityKind.Team && (CanLinkVerseDb || HasVerseDbLink);

}
