namespace Paperbunkr.Data.ComicVine.Scraping;

public enum ScrapeField
{
    Series,
    Number,
    Published,
    Released,
    Title,
    Crossovers,
    Writer,
    Penciller,
    Inker,
    CoverArtist,
    Colorist,
    Letterer,
    Editor,
    Summary,
    Imprint,
    Publisher,
    Volume,
    Characters,
    Teams,
    Locations,
    Webpage,

    Translator,
    AgeRating,
    Isbn,
    Upc,
    Genre,
    CommunityRating,

    Count,
    MainCharacterOrTeam,
    Concepts,
    SeriesGroup,
    StoryArcOrder,
}

public sealed class ScrapeFieldPolicy
{
    public static ScrapeFieldPolicy Default => new();

    public HashSet<ScrapeField> Enabled { get; init; } = new(Enum.GetValues<ScrapeField>());

    public bool OverwriteExisting { get; init; } = true;

    public bool IgnoreBlankValues { get; init; } = true;

    public bool ShouldWrite(ScrapeField field, bool hasCurrentValue, bool hasNewValue)
    {
        if (!Enabled.Contains(field))
        {
            return false;
        }

        bool ignoreBlankValues = field == ScrapeField.Number || IgnoreBlankValues;
        if (ignoreBlankValues && !hasNewValue)
        {
            return false;
        }

        return OverwriteExisting || !hasCurrentValue;
    }
}
