using System;

namespace Paperbunkr.App.Models;

public enum CollectionIconKind
{
    Symbol,

    Hero,

    Publisher,

    File,
}

public sealed record CollectionIcon(CollectionIconKind Kind, string Key)
{
    public const string HeroPrefix = "hero:";
    public const string PublisherPrefix = "publisher:";
    public const string FilePrefix = "file:";

    public static CollectionIcon? Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return null;
        }

        string value = stored.Trim();
        if (value.StartsWith(HeroPrefix, StringComparison.Ordinal))
        {
            return HeroGlyphs.Find(value[HeroPrefix.Length..]) is { } hero ? new CollectionIcon(CollectionIconKind.Hero, hero.Slug) : null;
        }

        if (value.StartsWith(PublisherPrefix, StringComparison.Ordinal))
        {
            string name = value[PublisherPrefix.Length..].Trim();
            return name.Length > 0 ? new CollectionIcon(CollectionIconKind.Publisher, name) : null;
        }

        if (value.StartsWith(FilePrefix, StringComparison.Ordinal))
        {
            string file = value[FilePrefix.Length..].Trim();
            return IsPlainFileName(file) ? new CollectionIcon(CollectionIconKind.File, file) : null;
        }

        return CollectionGlyphs.TryParse(value) is not null ? new CollectionIcon(CollectionIconKind.Symbol, value) : null;
    }

    public string ToStored() => Kind switch
    {
        CollectionIconKind.Hero => HeroPrefix + Key,
        CollectionIconKind.Publisher => PublisherPrefix + Key,
        CollectionIconKind.File => FilePrefix + Key,
        _ => Key,
    };

    private static bool IsPlainFileName(string file) =>
        file.Length > 0 && file.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0 && file is not "." and not ".." &&
        file.IndexOf('/') < 0 && file.IndexOf('\\') < 0;
}
