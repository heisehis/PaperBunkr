using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed partial class MetadataEntityDetailScreenViewModel
{
    private readonly EntityProfileCompletion _verseDbCompletion;
    private CancellationTokenSource? _verseDbSearchCancellation;
    private VerseDbEntityProfile? _verseDbPendingProfile;
    private VerseDbEntityMatch? _verseDbPendingMatch;

    [ObservableProperty] private bool _isVerseDbSearchOpen;
    [ObservableProperty] private bool _isVerseDbConfirmOpen;
    [ObservableProperty] private bool _isVerseDbReviewOpen;
    [ObservableProperty] private bool _isVerseDbBusy;
    [ObservableProperty] private string _verseDbSearchText = string.Empty;
    [ObservableProperty] private string _verseDbStatus = string.Empty;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasVerseDbMatches))] private IReadOnlyList<VerseDbEntityMatch> _verseDbMatches = Array.Empty<VerseDbEntityMatch>();
    [ObservableProperty] private VerseDbEntityMatch? _verseDbSelectedMatch;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasVerseDbFactReview), nameof(HasNoVerseDbProposals))]
    private IReadOnlyList<VerseDbProfileFactReview> _verseDbFactReview = Array.Empty<VerseDbProfileFactReview>();
    [ObservableProperty] private bool _verseDbApplyDescription;
    [ObservableProperty] private bool _verseDbApplyAliases;
    [ObservableProperty] private bool _verseDbApplyImage;

    public bool IsCharacter => Kind == ComicMetadataEntityKind.Character;

    public bool CanLinkVerseDb => EntityProfileCompletion.SupportsVerseDb(Kind) && !HasVerseDbLink;
    public string EntityKindLabel => Kind switch
    {
        ComicMetadataEntityKind.Team => "team",
        ComicMetadataEntityKind.Creator => "creator",
        ComicMetadataEntityKind.Publisher => "publisher",
        _ => "character",
    };
    public bool HasVerseDbLink => !string.IsNullOrWhiteSpace(_verseDbLinkedId);
    public bool HasVerseDbMatches => VerseDbMatches.Count > 0;
    public bool HasVerseDbAttribution => EntityProfileCompletion.SupportsVerseDb(Kind)
        && (_verseDbLinkedId is not null || _facts.Any(f => f.SourceProvider == ComicProvider.VerseDB));
    public string VerseDbCandidateTitle => VerseDbSelectedMatch?.Name ?? string.Empty;
    public string VerseDbCandidateDetail => VerseDbSelectedMatch?.Detail ?? string.Empty;
    public bool HasVerseDbDescriptionProposal => !string.IsNullOrWhiteSpace(_verseDbPendingProfile?.Profile.Description);
    public bool HasVerseDbAliasesProposal => _verseDbPendingProfile?.Profile.Aliases.Count > 0;
    public bool HasVerseDbImageProposal => !string.IsNullOrWhiteSpace(_verseDbPendingProfile?.Profile.ImageUrl);
    public bool CanPersistVerseDbProfile => _verseDbPendingProfile?.CanPersist != false;
    public bool CanApplyVerseDbDescription => CanPersistVerseDbProfile && !IsVerseDbDescriptionLocked;
    public bool CanApplyVerseDbAliases => CanPersistVerseDbProfile && !IsVerseDbAliasesLocked;
    public bool CanApplyVerseDbImage => CanPersistVerseDbProfile && Kind != ComicMetadataEntityKind.Publisher;
    public string VerseDbPersistenceNotice => CanPersistVerseDbProfile ? string.Empty
        : "VerseDB marked this response no-store. You can link this record, but its profile fields will not be saved.";
    public bool HasVerseDbFactReview => VerseDbFactReview.Count > 0;
    public bool HasNoVerseDbProposals => !HasVerseDbDescriptionProposal && !HasVerseDbAliasesProposal && !HasVerseDbImageProposal && !HasVerseDbFactReview;
    public bool IsVerseDbDescriptionLocked => _state?.Edited.HasFlag(EntityEditedFields.Description) == true
        || _facts.Any(fact => fact.FactKind == EntityFactKind.Description && fact.IsUserEdited);
    public bool IsVerseDbAliasesLocked => _state?.Edited.HasFlag(EntityEditedFields.Aliases) == true
        || _facts.Any(fact => fact.FactKind == EntityFactKind.Alias && fact.IsUserEdited);
    public string VerseDbProposedDescription => _verseDbPendingProfile?.Profile.Description ?? string.Empty;
    public string VerseDbProposedAliases => string.Join(", ", _verseDbPendingProfile?.Profile.Aliases ?? Array.Empty<string>());
    public string VerseDbCurrentDescription => string.IsNullOrWhiteSpace(_page?.Description)
        ? _facts.FirstOrDefault(fact => fact.FactKind == EntityFactKind.Description)?.Value ?? "(empty)"
        : _page.Description!;
    public string VerseDbCurrentAliases
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_page?.Aliases)) return _page.Aliases!;
            string aliases = string.Join(", ", _facts.Where(fact => fact.FactKind == EntityFactKind.Alias).Select(fact => fact.Value));
            return aliases.Length == 0 ? "(empty)" : aliases;
        }
    }
    public string VerseDbImageReviewText => _verseDbPendingProfile?.Profile.ImageUrl is { } url
        ? (string.Equals(_page?.ImageUrl, url, StringComparison.Ordinal) ? "Same image already in use" : "Use the VerseDB profile image")
        : string.Empty;

    private string? _verseDbLinkedId;

    private void SetVerseDbLinkedId(string? value)
    {
        _verseDbLinkedId = value;
        OnPropertyChanged(nameof(HasVerseDbLink));
        OnPropertyChanged(nameof(CanLinkVerseDb));
        OnPropertyChanged(nameof(HasVerseDbAttribution));
    }

    [RelayCommand]
    private async Task OpenVerseDbSearch()
    {
        if (!CanLinkVerseDb) return;
        VerseDbSearchText = Name;
        VerseDbStatus = string.Empty;
        VerseDbMatches = Array.Empty<VerseDbEntityMatch>();
        IsVerseDbSearchOpen = true;
        await SearchVerseDbEntities();
    }

    [RelayCommand]
    private async Task SearchVerseDbEntities()
    {
        if (!CanLinkVerseDb || string.IsNullOrWhiteSpace(VerseDbSearchText)) return;
        _verseDbSearchCancellation?.Cancel();
        _verseDbSearchCancellation?.Dispose();
        _verseDbSearchCancellation = new CancellationTokenSource();
        var cancellationToken = _verseDbSearchCancellation.Token;
        IsVerseDbBusy = true;
        VerseDbStatus = $"Searching VerseDB {EntityKindLabel}s…";
        VerseDbMatches = Array.Empty<VerseDbEntityMatch>();
        try
        {
            var matches = await _verseDbCompletion.SearchVerseDbEntitiesAsync(Kind, VerseDbSearchText, cancellationToken);
            if (cancellationToken.IsCancellationRequested) return;
            VerseDbMatches = matches;
            VerseDbStatus = matches.Count == 0 ? $"No {EntityKindLabel} matches found." : $"{matches.Count:N0} matches. Select one to review its identity.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { VerseDbStatus = ex.Message; }
        finally { if (!cancellationToken.IsCancellationRequested) IsVerseDbBusy = false; }
    }

    [RelayCommand]
    private void ChooseVerseDbMatch(VerseDbEntityMatch? match)
    {
        if (match is null || match.Kind != Kind) return;
        VerseDbStatus = string.Empty;
        _verseDbPendingMatch = match;
        VerseDbSelectedMatch = match;
        OnPropertyChanged(nameof(VerseDbCandidateTitle));
        OnPropertyChanged(nameof(VerseDbCandidateDetail));
        IsVerseDbConfirmOpen = true;
    }

    [RelayCommand]
    private async Task ConfirmVerseDbEntity()
    {
        if (_verseDbPendingMatch is not { } match || !CanLinkVerseDb || match.Kind != Kind) return;
        IsVerseDbBusy = true;
        VerseDbStatus = $"Loading the selected VerseDB {EntityKindLabel}…";
        try
        {
            var profile = await _verseDbCompletion.GetVerseDbEntityAsync(Kind, match.Id, CancellationToken.None);
            if (profile is null) { VerseDbStatus = "VerseDB no longer has that record."; return; }
            if (profile.Kind != Kind || !string.Equals(profile.Id, match.Id, StringComparison.Ordinal))
            {
                VerseDbStatus = "VerseDB returned a different record. Search again and review the intended result.";
                return;
            }
            _verseDbPendingProfile = profile;
            IsVerseDbConfirmOpen = false;
            IsVerseDbSearchOpen = false;
            PrepareVerseDbReview(profile);
        }
        catch (Exception ex) { VerseDbStatus = ex.Message; }
        finally { IsVerseDbBusy = false; }
    }

    [RelayCommand]
    private async Task RefreshVerseDbProfile()
    {
        using var context = _contexts();
        string? externalId = context.ComicMetadataExternalIds.AsNoTracking().Where(link => link.EntityKind == Kind
                && link.EntityId == EntityId && link.Provider == ComicProvider.VerseDB)
            .Select(link => link.ExternalId).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(externalId)) { if (CanLinkVerseDb) await OpenVerseDbSearch(); return; }
        IsVerseDbBusy = true;
        try
        {
            var profile = await _verseDbCompletion.GetVerseDbEntityAsync(Kind, externalId, CancellationToken.None);
            if (profile is null) { VerseDbStatus = $"The linked {EntityKindLabel} was not found on VerseDB."; return; }
            if (profile.Kind != Kind || !string.Equals(profile.Id, externalId, StringComparison.Ordinal))
            {
                VerseDbStatus = "VerseDB returned a different record. Check the saved link before applying fields.";
                return;
            }
            _verseDbPendingProfile = profile;
            PrepareVerseDbReview(profile);
        }
        catch (Exception ex) { VerseDbStatus = ex.Message; }
        finally { IsVerseDbBusy = false; }
    }

    private void PrepareVerseDbReview(VerseDbEntityProfile profile)
    {
        using var context = _contexts();
        var localFacts = context.EntityFacts.Where(fact => fact.Kind == Kind && fact.EntityId == EntityId)
            .ToList().GroupBy(fact => fact.FactKind).ToDictionary(group => group.Key, group => group.ToList());
        var proposals = (profile.Profile.Facts ?? Array.Empty<ProfileFact>()).Where(fact =>
                !string.IsNullOrWhiteSpace(fact.Value)
                && fact.Kind is not (EntityFactKind.Description or EntityFactKind.ImageUrl)
                && (fact.Kind != EntityFactKind.Alias || !string.IsNullOrWhiteSpace(fact.LanguageCode)))
            .GroupBy(fact => fact.Kind).Select(group =>
            {
                localFacts.TryGetValue(group.Key, out var local);
                bool locked = group.Key switch
                {
                    EntityFactKind.RealName => _state?.Edited.HasFlag(EntityEditedFields.RealName) == true || local?.Any(fact => fact.IsUserEdited) == true,
                    EntityFactKind.Description => IsVerseDbDescriptionLocked || local?.Any(fact => fact.IsUserEdited) == true,
                    EntityFactKind.Alias => IsVerseDbAliasesLocked || local?.Any(fact => fact.IsUserEdited) == true,
                    _ => local?.Any(fact => fact.IsUserEdited) == true,
                };
                string existing = string.Join("; ", local?.Select(fact => $"{FactSourceLabel(fact)}: {FormatFact(fact.Value, fact.Detail, fact.Count, fact.LanguageCode, fact.IsOriginalLanguage)}") ?? Enumerable.Empty<string>());
                var existingValues = EntityProfileFactResolver.Resolve(Kind, local ?? new List<EntityFact>())
                    .Where(fact => fact.FactKind == group.Key).ToList();
                var proposedValues = group.ToList();
                string proposed = string.Join("; ", proposedValues.Select(fact => FormatFact(fact.Value, fact.Detail, fact.Count,
                    fact.LanguageCode, fact.IsOriginalLanguage)).Distinct(StringComparer.OrdinalIgnoreCase));
                bool same = existingValues.Count == proposedValues.Count && proposedValues.All(proposedFact => existingValues.Any(existingFact =>
                    string.Equals(existingFact.Value, proposedFact.Value, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(existingFact.Detail, proposedFact.Detail, StringComparison.OrdinalIgnoreCase)
                    && existingFact.Count == proposedFact.Count
                    && string.Equals(existingFact.LanguageCode, proposedFact.LanguageCode, StringComparison.OrdinalIgnoreCase)
                    && existingFact.IsOriginalLanguage == proposedFact.IsOriginalLanguage));
                return (group.Key, existing, proposed, same, locked, HasExisting: existingValues.Count > 0,
                    Facts: (IReadOnlyList<ProfileFact>)group.ToList());
            })
            .Where(group => !group.same)
            .Select(group => new VerseDbProfileFactReview(group.Key, FactLabel(group.Key), group.existing, group.proposed,
                group.Facts, selected: !group.locked && CanPersistVerseDbProfile && !group.HasExisting,
                isLocked: group.locked, canApply: CanPersistVerseDbProfile))
            .ToList();
        VerseDbFactReview = proposals;
        string currentDescription = string.IsNullOrWhiteSpace(_page?.Description)
            ? _facts.FirstOrDefault(fact => fact.FactKind == EntityFactKind.Description)?.Value ?? string.Empty
            : _page.Description!;
        string currentAliases = !string.IsNullOrWhiteSpace(_page?.Aliases)
            ? _page.Aliases!
            : string.Join(", ", _facts.Where(fact => fact.FactKind == EntityFactKind.Alias).Select(fact => fact.Value));
        VerseDbApplyDescription = profile.CanPersist && !string.IsNullOrWhiteSpace(profile.Profile.Description)
            && !string.Equals(profile.Profile.Description, currentDescription, StringComparison.Ordinal)
            && !IsVerseDbDescriptionLocked
            && string.IsNullOrWhiteSpace(currentDescription);
        VerseDbApplyAliases = profile.CanPersist && profile.Profile.Aliases.Count > 0
            && !string.Equals(string.Join(", ", profile.Profile.Aliases), currentAliases, StringComparison.Ordinal)
            && !IsVerseDbAliasesLocked
            && string.IsNullOrWhiteSpace(currentAliases);
        VerseDbApplyImage = profile.CanPersist && Kind != ComicMetadataEntityKind.Publisher && !string.IsNullOrWhiteSpace(profile.Profile.ImageUrl)
            && !string.Equals(profile.Profile.ImageUrl, _page?.ImageUrl, StringComparison.Ordinal) && _page?.CustomImagePath is null;
        VerseDbStatus = string.Empty;
        IsVerseDbReviewOpen = true;
        foreach (string property in new[] { nameof(CanLinkVerseDb), nameof(HasVerseDbAttribution), nameof(IsVerseDbDescriptionLocked), nameof(IsVerseDbAliasesLocked),
            nameof(CanPersistVerseDbProfile), nameof(CanApplyVerseDbDescription), nameof(CanApplyVerseDbAliases), nameof(CanApplyVerseDbImage), nameof(VerseDbPersistenceNotice),
            nameof(HasVerseDbDescriptionProposal), nameof(HasVerseDbAliasesProposal), nameof(HasVerseDbImageProposal),
            nameof(HasVerseDbFactReview), nameof(HasNoVerseDbProposals),
            nameof(VerseDbProposedDescription), nameof(VerseDbProposedAliases), nameof(VerseDbCurrentDescription), nameof(VerseDbCurrentAliases), nameof(VerseDbImageReviewText), nameof(HasVerseDbAttribution) })
            OnPropertyChanged(property);
    }

    [RelayCommand]
    private async Task ApplyVerseDbProfile()
    {
        if (_verseDbPendingProfile is not { } profile) return;
        var facts = VerseDbFactReview.Where(row => row.IsSelected && !row.IsLocked && row.CanApply).SelectMany(row => row.Facts).ToList();
        IsVerseDbBusy = true;
        try
        {
            bool changed = await _verseDbCompletion.ApplyReviewedVerseDbProfileAsync(Kind, EntityId, profile,
                VerseDbApplyDescription, VerseDbApplyAliases, VerseDbApplyImage, facts, CancellationToken.None);
            if (!changed)
            {
                VerseDbStatus = "No selected fields could be applied. Choose at least one unlocked field or cancel the review.";
                return;
            }
            IsVerseDbReviewOpen = false;
            _verseDbPendingProfile = null;
            SetVerseDbLinkedId(profile.Id);
            VerseDbStatus = "VerseDB profile updates applied.";
            OnPropertyChanged(nameof(HasVerseDbAttribution));
            Refresh();
        }
        catch (Exception ex) { VerseDbStatus = ex.Message; }
        finally { IsVerseDbBusy = false; }
    }

    [RelayCommand] private void CloseVerseDbSearch() => IsVerseDbSearchOpen = false;
    [RelayCommand] private void CancelVerseDbConfirmation() { IsVerseDbConfirmOpen = false; _verseDbPendingMatch = null; }
    [RelayCommand] private void CancelVerseDbReview() { IsVerseDbReviewOpen = false; _verseDbPendingProfile = null; }
    [RelayCommand] private void OpenVerseDbAttribution() => OpenUrl?.Invoke("https://versedb.com");
    [RelayCommand] private void OpenVerseDbRecord() => OpenUrl?.Invoke(_verseDbPendingProfile?.Url ?? _verseDbPendingMatch?.Url ?? "https://versedb.com");

    private static string FactSourceLabel(EntityFact fact) => fact.SourceKind == EntityFactSourceKind.User || fact.IsUserEdited ? "You"
        : fact.SourceKind == EntityFactSourceKind.Provider ? fact.SourceProvider switch
        {
            ComicProvider.VerseDB => "VerseDB",
            ComicProvider.Metron => "Metron",
            ComicProvider.ComicVine => "ComicVine",
            _ => "Existing",
        }
        : "Existing";

    private static string FormatFact(string value, string? detail, int? count, string? languageCode, bool isOriginalLanguage)
    {
        var qualifiers = new List<string>();
        if (!string.IsNullOrWhiteSpace(languageCode)) qualifiers.Add(isOriginalLanguage ? $"{languageCode} · original" : languageCode);
        if (!string.IsNullOrWhiteSpace(detail)) qualifiers.Add(detail);
        if (qualifiers.Count == 0 && count is int countValue && !string.Equals(value, countValue.ToString(), StringComparison.Ordinal))
            qualifiers.Add(countValue.ToString());
        return qualifiers.Count == 0 ? value : $"{value} ({string.Join(" · ", qualifiers)})";
    }

    private static string FactLabel(EntityFactKind kind) => kind switch
    {
        EntityFactKind.RealName => "Real name", EntityFactKind.Power => "Powers", EntityFactKind.Ability => "Abilities",
        EntityFactKind.Weakness => "Weaknesses", EntityFactKind.Equipment => "Equipment", EntityFactKind.Gender => "Gender",
        EntityFactKind.Birthday => "Birthday", EntityFactKind.Born => "Born", EntityFactKind.Race => "Race",
        EntityFactKind.Birthplace => "Birthplace", EntityFactKind.Origin => "Origin", EntityFactKind.Occupation => "Occupation",
        EntityFactKind.Height => "Height", EntityFactKind.Weight => "Weight", EntityFactKind.Citizenship => "Citizenship",
        EntityFactKind.Education => "Education", EntityFactKind.EyeColor => "Eye color", EntityFactKind.HairColor => "Hair color",
        EntityFactKind.Role => "Role", EntityFactKind.Alias => "Alias", EntityFactKind.Description => "Description",
        EntityFactKind.Link => "Links", EntityFactKind.LocalizedName => "Localized names", EntityFactKind.OriginalLanguage => "Original language",
        EntityFactKind.AlterEgo => "Alter ego", EntityFactKind.IsRealPerson => "Real person", EntityFactKind.RightsStatus => "Rights status",
        EntityFactKind.AppearanceCount => "Appearances", EntityFactKind.SeriesCount => "Series", EntityFactKind.TeamCount => "Teams",
        EntityFactKind.StoryArcCount => "Story arcs", EntityFactKind.FormationDate => "Formed", EntityFactKind.DisbandedDate => "Disbanded",
        EntityFactKind.Headquarters => "Headquarters", EntityFactKind.MemberCount => "Members", EntityFactKind.PublicListCount => "Public lists",
        EntityFactKind.BirthDate => "Born", EntityFactKind.DeathDate => "Died", EntityFactKind.Country => "Country",
        EntityFactKind.Award => "Awards", EntityFactKind.FoundedYear => "Founded", EntityFactKind.FirstPublishedYear => "First published",
        EntityFactKind.ParentCompany => "Parent company", EntityFactKind.Website => "Website", EntityFactKind.Status => "Status",
        EntityFactKind.Publisher => "Publisher", EntityFactKind.CreditCount => "Credits", EntityFactKind.CharacterCount => "Characters",
        _ => kind.ToString(),
    };
}

public sealed partial class VerseDbProfileFactReview : ObservableObject
{
    public VerseDbProfileFactReview(EntityFactKind kind, string label, string existingValue, string proposedValue,
        IReadOnlyList<ProfileFact> facts, bool selected, bool isLocked, bool canApply)
    {
        Kind = kind; Label = label; ExistingValue = string.IsNullOrWhiteSpace(existingValue) ? "(empty)" : existingValue;
        ProposedValue = proposedValue; Facts = facts; _isSelected = selected; IsLocked = isLocked; CanApply = canApply;
    }

    public EntityFactKind Kind { get; }
    public string Label { get; }
    public string ExistingValue { get; }
    public string ProposedValue { get; }
    public IReadOnlyList<ProfileFact> Facts { get; }
    public bool IsLocked { get; }
    public bool CanApply { get; }
    [ObservableProperty] private bool _isSelected;
}
