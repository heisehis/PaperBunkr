using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class MetadataEntityDetailScreenViewModel
{
    public EntityProfileSheetModel ProfileSheet { get; private set; } = EntityProfileSheetModel.Empty;

    public void RefreshProfileSheet()
    {
        var canonical = EntityProfileFactResolver.Resolve(Kind, _facts)
            .Where(fact => fact.FactKind != EntityFactKind.ImageUrl)
            .Where(fact => !string.IsNullOrWhiteSpace(fact.Value) || fact.Count is not null)
            .Where(fact => !BioHidden || fact.FactKind is not (EntityFactKind.RealName or EntityFactKind.Description))
            .ToList();
        var entries = canonical.Select(fact => new ProfileSheetEntry(fact.FactKind, SheetFactRow(fact))).ToList();

        if (!entries.Any(entry => entry.Kind == EntityFactKind.Alias) && !string.IsNullOrWhiteSpace(_page?.Aliases))
            entries.Add(new ProfileSheetEntry(EntityFactKind.Alias, new EntityProfileFactRow("Known as", _page.Aliases!, null,
                _state?.Edited.HasFlag(EntityEditedFields.Aliases) == true ? "User" : "ExistingLegacy", null)));

        if (!IsPublisher && !BioHidden && !entries.Any(entry => entry.Kind == EntityFactKind.Description)
            && !string.IsNullOrWhiteSpace(Description))
            entries.Add(new ProfileSheetEntry(EntityFactKind.Description, new EntityProfileFactRow("Bio", Description, null,
                _state?.Edited.HasFlag(EntityEditedFields.Description) == true ? "User" : "ExistingLegacy", null)));

        if (!entries.Any(entry => entry.Kind == EntityFactKind.Publisher) && !string.IsNullOrWhiteSpace(_publisher))
            entries.Add(new ProfileSheetEntry(EntityFactKind.Publisher,
                new EntityProfileFactRow("Publisher", _publisher, null, "Local", null)));

        var stats = new List<EntityProfileSheetStat>();
        if (!IsPublisher && _page is not null)
            stats.Add(new EntityProfileSheetStat(IsCreator ? "Local credits" : "Your shelf", ShelfCount.ToString("N0", CultureInfo.CurrentCulture),
                $"{ReadShelfCount:N0} read · {Math.Max(0, ShelfCount - ReadShelfCount):N0} unread", "Local"));
        foreach (var entry in entries.Where(entry => entry.Kind is { } kind && SheetCountFact(kind)))
            stats.Add(new EntityProfileSheetStat(entry.Row.Label, entry.Row.DisplayValue,
                entry.Row.Detail ?? "Catalog count", entry.Row.SourceLabel));
        var identity = new List<EntityProfileFactRow>();
        var additional = new List<EntityProfileFactRow>();
        EntityProfileFactRow? biography = null;
        var publisher = new List<EntityProfileFactRow>();
        var roster = new List<EntityProfileFactRow>();
        var awards = new List<EntityProfileFactRow>();
        var powers = new List<EntityProfileFactRow>();
        var groups = new List<EntityProfileSheetGroup>();
        foreach (var entry in entries)
        {
            if (entry.Kind is { } countKind && SheetCountFact(countKind)) continue;
            if (entry.Kind is EntityFactKind.Ally or EntityFactKind.Enemy or EntityFactKind.Team
                || entry.Kind == EntityFactKind.Member && Kind != ComicMetadataEntityKind.Team) continue;
            if (IsPublisher)
            {
                if (entry.Kind is EntityFactKind.FoundedYear or EntityFactKind.FirstPublishedYear or EntityFactKind.Headquarters
                    or EntityFactKind.ParentCompany or EntityFactKind.Website or EntityFactKind.Status or EntityFactKind.Alias)
                    publisher.Add(entry.Row);
                continue;
            }
            if (entry.Kind == EntityFactKind.Description) biography = entry.Row;
            else if (entry.Kind == EntityFactKind.Power) powers.Add(entry.Row);
            else if (entry.Kind == EntityFactKind.Member && Kind == ComicMetadataEntityKind.Team) roster.Add(entry.Row);
            else if (entry.Kind == EntityFactKind.Award && IsCreator) awards.Add(entry.Row);
            else if (entry.Kind is EntityFactKind.Ability or EntityFactKind.Weakness or EntityFactKind.Equipment
                || entry.Kind == EntityFactKind.Role && !IsCreator) { }
            else if (SheetIdentityFact(entry.Kind)) identity.Add(entry.Row);
            else additional.Add(entry.Row);
        }

        foreach (var specification in new[]
        {
            ("Weaknesses", new[] { EntityFactKind.Weakness }),
            ("Equipment", new[] { EntityFactKind.Equipment }),
            ("Abilities & roles", new[] { EntityFactKind.Ability, EntityFactKind.Role }),
        })
        {
            var rows = entries.Where(entry => entry.Kind is { } kind && specification.Item2.Contains(kind)
                && !(IsCreator && kind == EntityFactKind.Role)).Select(entry => entry.Row).ToList();
            if (rows.Count > 0) groups.Add(new EntityProfileSheetGroup(specification.Item1, rows));
        }

        string? status = IsLoading || IsVerseDbBusy ? "Loading profile…"
            : HasProfileNote ? ProfileNote : HasError ? ErrorMessage : null;
        ProfileSheet = new EntityProfileSheetModel(
            IsPublisher, IsCreator ? "Career" : Kind switch
            {
                ComicMetadataEntityKind.Character => "Character profile",
                ComicMetadataEntityKind.Team => "Team profile",
                ComicMetadataEntityKind.Location => "Location profile",
                _ => "Profile",
            },
            IsCreator ? "Career facts" : Kind == ComicMetadataEntityKind.Team ? "About the team"
                : IsCharacter ? "Identity" : "About the place",
            stats, identity, additional, biography, publisher, powers, groups, roster.Take(6).ToList(), awards,
            HasVerseDbAttribution, OpenVerseDbAttributionCommand, status ?? string.Empty,
            new RelayCommand(() => RequestSectionNavigation(EntityTabIds.Connections, EntitySectionIds.ConnectionsFacts)));
        OnPropertyChanged(nameof(ProfileSheet));
    }

    private EntityProfileFactRow SheetFactRow(EntityFact fact)
    {
        var row = FactRow(fact, fact.FactKind is EntityFactKind.Power or EntityFactKind.Ability or EntityFactKind.Weakness or EntityFactKind.Equipment) with
        {
            Label = fact.FactKind switch
            {
                EntityFactKind.Alias => "Known as",
                EntityFactKind.Description => "Bio",
                EntityFactKind.Creator => "Created by",
                EntityFactKind.AlterEgo => "Other identities",
                _ => FactLabel(fact.FactKind),
            },
            SourceKind = fact.IsUserEdited ? "User" : fact.SourceKind.ToString(),
        };
        if (fact.FactKind is EntityFactKind.BirthDate or EntityFactKind.DeathDate or EntityFactKind.Birthday
            or EntityFactKind.FormationDate or EntityFactKind.DisbandedDate)
            row = row with { Value = FullDateText(row.Value) };
        ComicMetadataEntityKind? target = fact.FactKind switch
        {
            EntityFactKind.Creator => ComicMetadataEntityKind.Creator,
            EntityFactKind.Team => ComicMetadataEntityKind.Team,
            EntityFactKind.Member or EntityFactKind.Ally or EntityFactKind.Enemy => ComicMetadataEntityKind.Character,
            _ => null,
        };
        if (target is { } kind && _linked.TryGetValue((kind, fact.Value.ToLowerInvariant()), out var linked))
            row = row with { Command = new RelayCommand(() => OpenEntity?.Invoke(kind, linked.Id, _continuityId)) };
        return row;
    }

    private static bool SheetIdentityFact(EntityFactKind? kind) => kind is null or EntityFactKind.RealName or EntityFactKind.Alias
        or EntityFactKind.LocalizedName or EntityFactKind.OriginalLanguage or EntityFactKind.AlterEgo or EntityFactKind.IsRealPerson
        or EntityFactKind.RightsStatus or EntityFactKind.Gender or EntityFactKind.Birthday or EntityFactKind.Race
        or EntityFactKind.Birthplace or EntityFactKind.Occupation or EntityFactKind.Height or EntityFactKind.Weight
        or EntityFactKind.Citizenship or EntityFactKind.Education or EntityFactKind.EyeColor or EntityFactKind.HairColor
        or EntityFactKind.Publisher or EntityFactKind.FormationDate or EntityFactKind.DisbandedDate or EntityFactKind.Headquarters
        or EntityFactKind.Status or EntityFactKind.Born or EntityFactKind.BirthDate or EntityFactKind.DeathDate or EntityFactKind.Country
        or EntityFactKind.Role or EntityFactKind.Link or EntityFactKind.Website;

    private static bool SheetCountFact(EntityFactKind kind) => kind is EntityFactKind.AppearanceCount or EntityFactKind.SeriesCount
        or EntityFactKind.TeamCount or EntityFactKind.StoryArcCount or EntityFactKind.MemberCount or EntityFactKind.PublicListCount
        or EntityFactKind.CreditCount or EntityFactKind.CharacterCount;

    private sealed record ProfileSheetEntry(EntityFactKind? Kind, EntityProfileFactRow Row);
}

public sealed record EntityProfileSheetStat(string Label, string Value, string Detail, string Source)
{
    public bool IsVerseDb => Source == "VerseDB";
    public bool IsLocal => Source == "Local";
    public string SourceNote => $"Source: {Source}";
}
public sealed record EntityProfileSheetGroup(string Title, IReadOnlyList<EntityProfileFactRow> Rows)
{
    public string Source => string.Join(" · ", Rows.Select(row => row.SourceLabel).Distinct());
    public IReadOnlyList<EntityProfileSheetChip> Chips => Rows.Select(row => new EntityProfileSheetChip(row)).ToList();
}

public sealed record EntityProfileSheetChip(EntityProfileFactRow Row)
{
    public string Text => string.Join(" · ", new[] { Row.DisplayValue, Row.Detail, Row.HasLanguage ? Row.LanguageLabel : null }
        .Where(value => !string.IsNullOrWhiteSpace(value)));
    public string AccessibleName => $"{Text} · Source: {Row.SourceLabel}";
    public ICommand? Command => Row.Command;
    public bool HasCommand => Row.HasCommand;
}

public sealed record EntityProfileSheetModel(bool IsPublisher, string Heading, string IdentityHeading,
    IReadOnlyList<EntityProfileSheetStat> Stats, IReadOnlyList<EntityProfileFactRow> Identity,
    IReadOnlyList<EntityProfileFactRow> Additional, EntityProfileFactRow? Biography, IReadOnlyList<EntityProfileFactRow> Publisher,
    IReadOnlyList<EntityProfileFactRow> Powers, IReadOnlyList<EntityProfileSheetGroup> AbilityGroups,
    IReadOnlyList<EntityProfileFactRow> Roster, IReadOnlyList<EntityProfileFactRow> Awards,
    bool HasVerseDbAttribution, ICommand? OpenVerseDbAttributionCommand, string Status, ICommand? OpenRosterCommand)
{
    public string IdentitySource => Sources(Identity);
    public string RosterSource => Sources(Roster);
    public string PublisherSource => Sources(Publisher);
    private static string Sources(IEnumerable<EntityProfileFactRow> rows) => string.Join(" · ", rows.Select(row => row.SourceLabel).Distinct());
    public IReadOnlyList<EntityProfileSheetChip> RosterChips => Roster.Select(row => new EntityProfileSheetChip(row)).ToList();
    public static EntityProfileSheetModel Empty { get; } = new(false, string.Empty, string.Empty,
        Array.Empty<EntityProfileSheetStat>(), Array.Empty<EntityProfileFactRow>(), Array.Empty<EntityProfileFactRow>(),
        null, Array.Empty<EntityProfileFactRow>(), Array.Empty<EntityProfileFactRow>(), Array.Empty<EntityProfileSheetGroup>(),
        Array.Empty<EntityProfileFactRow>(), Array.Empty<EntityProfileFactRow>(), false, null, string.Empty, null);
    public bool IsSheet => !IsPublisher;
    public bool HasIdentity => Identity.Count > 0;
    public bool HasAdditional => Additional.Count > 0;
    public bool HasBiography => Biography is not null;
    public bool HasSourceAwareFacts => HasAdditional || HasBiography;
    public bool HasPowers => Powers.Count > 0;
    public bool HasAbilities => AbilityGroups.Count > 0;
    public bool HasPowerPanel => HasPowers || HasAbilities;
    public bool HasRoster => Roster.Count > 0;
    public bool HasAwards => Awards.Count > 0;
    public bool HasRightColumn => HasPowerPanel || HasRoster || HasAwards;
    public bool HasStatus => Status.Length > 0;
    public string PowerSource => string.Join(" · ", Powers.Select(row => row.SourceLabel).Distinct());
    public string AwardSource => string.Join(" · ", Awards.Select(row => row.SourceLabel).Distinct());
    public IReadOnlyList<EntityProfileSheetChip> PowerChips => Powers.DistinctBy(row => row.Value, StringComparer.OrdinalIgnoreCase)
        .Select(row => new EntityProfileSheetChip(row)).ToList();
    public IReadOnlyList<EntityProfileSheetChip> AwardChips => Awards.Select(row => new EntityProfileSheetChip(row)).ToList();
}
