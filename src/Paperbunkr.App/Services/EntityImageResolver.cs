using System;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public enum EntityImageKind
{
    Custom,

    Provider,

    FirstAppearanceCover,

    Initials,
}

public sealed record EntityImageChoice(EntityImageKind Kind, string? Path, int? CoverIssueId, string Initials);

public static class EntityImageResolver
{
    public static EntityImageChoice Choose(
        string name, string? customImagePath, string? imageUrl, int? firstAppearanceIssueId,
        Func<string?, bool>? hasCustom = null, Func<string?, bool>? hasProvider = null)
    {
        hasCustom ??= EntityImageCache.HasCustomImage;
        hasProvider ??= EntityImageCache.HasProviderImage;
        string initials = Initials(name);

        if (hasCustom(customImagePath))
        {
            return new EntityImageChoice(EntityImageKind.Custom, EntityImageCache.CustomPath(customImagePath!), null, initials);
        }

        if (hasProvider(imageUrl))
        {
            return new EntityImageChoice(EntityImageKind.Provider, EntityImageCache.ProviderPath(imageUrl!), null, initials);
        }

        return firstAppearanceIssueId is int issueId
            ? new EntityImageChoice(EntityImageKind.FirstAppearanceCover, null, issueId, initials)
            : new EntityImageChoice(EntityImageKind.Initials, null, null, initials);
    }

    public static EntityImageChoice Choose(Character c, int? firstAppearanceIssueId) => Choose(c.Name, c.CustomImagePath, c.ImageUrl, firstAppearanceIssueId);

    public static EntityImageChoice Choose(Team t, int? firstAppearanceIssueId) => Choose(t.Name, t.CustomImagePath, t.ImageUrl, firstAppearanceIssueId);

    public static EntityImageChoice Choose(Creator c, int? firstAppearanceIssueId) => Choose(c.Name, c.CustomImagePath, c.ImageUrl, firstAppearanceIssueId);

    public static string Initials(string? name)
    {
        var words = (name ?? string.Empty)
            .Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.FirstOrDefault(char.IsLetterOrDigit))
            .Where(ch => ch != default)
            .ToList();
        return words.Count switch
        {
            0 => "?",
            1 => char.ToUpperInvariant(words[0]).ToString(),
            _ => string.Concat(char.ToUpperInvariant(words[0]), char.ToUpperInvariant(words[^1])),
        };
    }
}
