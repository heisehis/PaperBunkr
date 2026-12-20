using System.Globalization;
using System.Linq;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ComicMetadataExternalIdSync
{
    public static void SyncFromIssueDetails(PaperbunkrDbContext context, int issueId, ComicProvider provider, ComicVineIssueDetails details)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            return;
        }

        IssueUniverseEvidenceSync.SyncFromIssueDetails(context, issueId, provider, details.Universes);
        IssueProviderStoryArcEvidenceSync.SyncFromIssueDetails(context, issueId, provider, details.StoryArcs);

        var currentCharacters = CharacterResolver.ParseNames(issue.Characters);
        var currentTeams = TeamResolver.ParseNames(issue.Teams);
        var currentLocations = LocationResolver.ParseNames(issue.Locations);
        var currentCreators = new[] { issue.Writer, issue.Penciller, issue.Inker, issue.Colorist, issue.Letterer, issue.CoverArtist, issue.Editor, issue.Translator }
            .SelectMany(CharacterResolver.ParseNames)
            .ToList();

        foreach (var character in details.Characters.Where(c => currentCharacters.Contains(c.Name, StringComparer.OrdinalIgnoreCase)))
        {
            Attach(context, ComicMetadataEntityKind.Character, provider, character, () => CharacterResolver.GetOrCreate(context, character.Name).Id);
        }

        foreach (var team in details.Teams.Where(t => currentTeams.Contains(t.Name, StringComparer.OrdinalIgnoreCase)))
        {
            Attach(context, ComicMetadataEntityKind.Team, provider, team, () => TeamResolver.GetOrCreate(context, team.Name).Id);
        }

        foreach (var location in details.Locations.Where(l => currentLocations.Contains(l.Name, StringComparer.OrdinalIgnoreCase)))
        {
            Attach(context, ComicMetadataEntityKind.Location, provider, location, () => LocationResolver.GetOrCreate(context, location.Name).Id);
        }

        foreach (var credit in details.Credits.Where(c => c.CreatorExternalId is not null && currentCreators.Contains(c.Name, StringComparer.OrdinalIgnoreCase)))
        {
            Attach(context, ComicMetadataEntityKind.Creator, provider, new ComicVineIdName(credit.CreatorExternalId, credit.Name),
                () => CreatorResolver.GetOrCreate(context, credit.Name).Id);
        }
    }

    private static void Attach(PaperbunkrDbContext context, ComicMetadataEntityKind kind, ComicProvider provider, ComicVineIdName idName, Func<int> resolveEntityId)
    {
        if (idName.ExternalId is not int externalId || string.IsNullOrWhiteSpace(idName.Name))
        {
            return;
        }

        AttachEntityId(context, kind, provider, resolveEntityId(), externalId);
    }

    private static bool EntityExists(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int entityId) => kind switch
    {
        ComicMetadataEntityKind.Character => context.Characters.Any(c => c.Id == entityId),
        ComicMetadataEntityKind.Team => context.Teams.Any(t => t.Id == entityId),
        _ => true,
    };

    public static void AttachEntityId(PaperbunkrDbContext context, ComicMetadataEntityKind kind, ComicProvider provider, int entityId, int externalId)
    {
        string externalIdText = externalId.ToString(CultureInfo.InvariantCulture);

        var existing = context.ComicMetadataExternalIds
            .FirstOrDefault(e => e.EntityKind == kind && e.EntityId == entityId && e.Provider == provider);

        if (existing is null)
        {
            var owner = context.ComicMetadataExternalIds
                .FirstOrDefault(e => e.EntityKind == kind && e.Provider == provider && e.ExternalId == externalIdText);
            if (owner is not null)
            {
                if (EntityExists(context, kind, owner.EntityId))
                {
                    return;
                }

                context.ComicMetadataExternalIds.Remove(owner);
            }

            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = kind,
                EntityId = entityId,
                Provider = provider,
                ExternalId = externalIdText,
            });
            context.SaveChanges();
        }
        else if (existing.ExternalId != externalIdText)
        {
            bool takenByAnotherEntity = context.ComicMetadataExternalIds
                .Any(e => e.EntityKind == kind && e.Provider == provider && e.ExternalId == externalIdText && e.Id != existing.Id);
            if (takenByAnotherEntity)
            {
                return;
            }

            existing.ExternalId = externalIdText;
            context.SaveChanges();
        }
    }
}
