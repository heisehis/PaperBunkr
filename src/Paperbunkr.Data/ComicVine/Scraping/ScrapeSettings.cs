using System.Linq;
using System.Text.Json;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine.Scraping;

public sealed class ScrapeSettings
{
    public bool OverwriteExisting { get; set; } = true;

    public bool IgnoreBlankValues { get; set; }

    public bool AutoChooseTopMatch { get; set; }

    public bool ConfirmIssueMatch { get; set; } = true;

    public ComicProvider DefaultProvider { get; set; } = ComicProvider.Metron;

    public int ProviderOrderVersion { get; set; } = CurrentProviderOrderVersion;

    private const int CurrentProviderOrderVersion = 1;

    public bool FallBackToComicVine { get; set; } = true;

    public ScrapeSpeed Speed { get; set; } = ScrapeSpeed.Balanced;

    public bool PreviewChanges { get; set; } = true;

    public bool FillBlanksFromComicVine { get; set; }

    public Dictionary<ScrapeField, ComicProvider> FieldSourcePreference { get; set; } = new();

    public static readonly IReadOnlyList<ScrapeField> SourcePreferableFields = new[]
    {
        ScrapeField.Title, ScrapeField.Summary, ScrapeField.Published, ScrapeField.Released, ScrapeField.Writer, ScrapeField.Penciller, ScrapeField.Inker,
        ScrapeField.Colorist, ScrapeField.Letterer, ScrapeField.CoverArtist, ScrapeField.Editor, ScrapeField.Translator, ScrapeField.Characters,
        ScrapeField.Teams, ScrapeField.Locations, ScrapeField.MainCharacterOrTeam, ScrapeField.Crossovers, ScrapeField.SeriesGroup, ScrapeField.Genre,
        ScrapeField.Concepts, ScrapeField.AgeRating, ScrapeField.CommunityRating, ScrapeField.Isbn, ScrapeField.Upc, ScrapeField.Webpage, ScrapeField.Imprint,
    };

    public bool ScrapeNewFiles { get; set; } = true;

    public ScrapeStrictness Strictness { get; set; } = ScrapeStrictness.Balanced;

    public HashSet<ScrapeField> EnabledScrapeFields { get; set; } = new(Enum.GetValues<ScrapeField>());

    public int FieldSetVersion { get; set; }

    private const int CurrentFieldSetVersion = 1;

    private static readonly ScrapeField[] FieldsAddedAfterVersion0 =
        [ScrapeField.Count, ScrapeField.MainCharacterOrTeam, ScrapeField.Concepts, ScrapeField.SeriesGroup, ScrapeField.StoryArcOrder];

    public Dictionary<string, string> ImprintOverrides { get; set; } = new();

    public bool ConvertImprints { get; set; } = true;

    public bool ForceSeriesArt { get; set; } = true;

    public bool ShowCovers { get; set; } = true;

    public int ScrapeDelayMs { get; set; } = 1000;

    public Dictionary<string, string> PublisherAliases { get; set; } = new();

    public int? IgnoreVolumesBeforeYear { get; set; }

    public int? IgnoreVolumesAfterYear { get; set; }

    public int? MaxSearchResults { get; set; } = 100;

    public MatchGroupMode MatchGroupMode { get; set; } = MatchGroupMode.Kind;

    public List<string> MatchColumns { get; set; } = new();

    public int? NeverIgnoreThreshold { get; set; }

    public HashSet<string> IgnoredPublishers { get; set; } = new();

    public HashSet<string> IgnoredSearchTerms { get; set; } = new();

    public ScrapeFieldPolicy ToPolicy() => new()
    {
        Enabled = new HashSet<ScrapeField>(EnabledScrapeFields),
        OverwriteExisting = OverwriteExisting,
        IgnoreBlankValues = IgnoreBlankValues,
    };

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public static ScrapeSettings Load(PaperbunkrDbContext context)
    {
        var row = context.ScrapeSettingsRows.FirstOrDefault(r => r.Id == 1);
        if (row is null || string.IsNullOrWhiteSpace(row.Json))
        {
            return new ScrapeSettings();
        }

        try
        {
            var loaded = JsonSerializer.Deserialize<ScrapeSettings>(row.Json, Json) ?? new ScrapeSettings();
            if (!row.Json.Contains("\"" + nameof(ProviderOrderVersion) + "\"", StringComparison.Ordinal))
            {
                loaded.ProviderOrderVersion = 0;
            }

            if (loaded.FieldSetVersion < CurrentFieldSetVersion)
            {
                foreach (var field in FieldsAddedAfterVersion0)
                {
                    loaded.EnabledScrapeFields.Add(field);
                }

                loaded.FieldSetVersion = CurrentFieldSetVersion;
            }

            if (loaded.ProviderOrderVersion < CurrentProviderOrderVersion)
            {
                loaded.DefaultProvider = ComicProvider.Metron;
                loaded.ProviderOrderVersion = CurrentProviderOrderVersion;
            }

            return loaded;
        }
        catch (JsonException)
        {
            return new ScrapeSettings();
        }
    }

    public void Save(PaperbunkrDbContext context)
    {
        var row = context.ScrapeSettingsRows.FirstOrDefault(r => r.Id == 1);
        if (row is null)
        {
            row = new ScrapeSettingsRow { Id = 1 };
            context.ScrapeSettingsRows.Add(row);
        }

        FieldSetVersion = CurrentFieldSetVersion;
        row.Json = JsonSerializer.Serialize(this, Json);
        context.SaveChanges();
    }
}

public enum ScrapeSpeed
{
    Careful,

    Balanced,

    Fast,
}

public enum ScrapeStrictness
{
    Lenient,
    Balanced,
    Strict,
}

public class ScrapeSettingsRow
{
    public int Id { get; set; }

    public string Json { get; set; } = string.Empty;
}
