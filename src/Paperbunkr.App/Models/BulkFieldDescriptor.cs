using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public enum FieldKind
{
    Text,
    Boolean,
    Rating,

    Enum,

    Numeric,
}

public sealed record BulkFieldDescriptor(
    string Label,
    string Group,
    FieldKind Kind,
    bool IsListField,
    Func<Issue, string?> Get,
    Action<Issue, string?> Set,
    IReadOnlyList<string>? Options = null,
    IReadOnlyList<string>? Autocomplete = null,
    VocabField? Vocab = null,
    int NumericMin = 0,
    int? NumericMax = null,
    bool NumericAllowsText = false);

public static class BulkFieldRegistry
{
    public const string Main = "Main";
    public const string Artists = "Artists";
    public const string PlotAndNotes = "Plot & Notes";

    public const string ContentTypeLabel = "Content Type";

    private static string? Norm(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? ParseInt(string? value) => int.TryParse(value, out int result) ? result : null;

    public static bool IsSeriesOwned(BulkFieldDescriptor field) => field.Label is ContentTypeLabel or "Status" or "Reading Status";

    public static IEnumerable<BulkFieldDescriptor> IssueOwned => All.Where(f => !IsSeriesOwned(f));

    public static BulkFieldDescriptor Find(string label) =>
        All.FirstOrDefault(f => f.Label == label)
        ?? throw new ArgumentException($"No BulkFieldDescriptor with label '{label}'.", nameof(label));

    private static BulkFieldDescriptor Text(string label, string group, Func<Issue, string?> get, Action<Issue, string?> set, bool isList = false, IReadOnlyList<string>? autocomplete = null, VocabField? vocab = null) =>
        new(label, group, FieldKind.Text, isList, get, (i, v) => set(i, Norm(v)), Autocomplete: autocomplete, Vocab: vocab);

    private static BulkFieldDescriptor Numeric(string label, string group, Func<Issue, int?> get, Action<Issue, int?> set, int min = 0, int? max = null) =>
        new(label, group, FieldKind.Numeric, IsListField: false, i => get(i)?.ToString(), (i, v) => set(i, ParseInt(v)), NumericMin: min, NumericMax: max);

    private static BulkFieldDescriptor NumericText(string label, string group, Func<Issue, string?> get, Action<Issue, string?> set) =>
        new(label, group, FieldKind.Numeric, IsListField: false, get, (i, v) => set(i, Norm(v)), NumericAllowsText: true);

    public static readonly BulkFieldDescriptor[] All =
    {
        NumericText("Number", Main, i => i.EffectiveNumber(), (i, v) => i.Number = v),
        Text("UPC", Main, i => i.Upc, (i, v) => i.Upc = v),
        Text("ISBN", Main, i => i.ISBN, (i, v) => i.ISBN = v),
        Numeric("Count", Main, i => i.Count, (i, v) => i.Count = v, min: 0),
        NumericText("Volume", Main, i => i.EffectiveVolume(), (i, v) => i.Volume = v),
        Numeric("Year", Main, i => i.EffectiveYear(), (i, v) => i.Year = v, min: 0, max: 9999),
        Numeric("Month", Main, i => i.Month, (i, v) => i.Month = v, min: 1, max: 12),
        Numeric("Day", Main, i => i.Day, (i, v) => i.Day = v, min: 1, max: 31),
        Text("Title", Main, i => i.Title, (i, v) => i.Title = v, vocab: VocabField.Title),
        Text("Alternate Series", Main, i => i.AlternateSeries, (i, v) => i.AlternateSeries = v, vocab: VocabField.AlternateSeries),
        NumericText("Alternate Number", Main, i => i.AlternateNumber, (i, v) => i.AlternateNumber = v),
        Numeric("Alternate Count", Main, i => i.AlternateCount, (i, v) => i.AlternateCount = v, min: 0),
        Text("Series Group", Main, i => i.SeriesGroup, (i, v) => i.SeriesGroup = v, vocab: VocabField.SeriesGroup),
        Text("Story Arc", Main, i => i.StoryArc, (i, v) => i.StoryArc = v, vocab: VocabField.StoryArc),
        Text("Genre", Main, i => i.JoinedGenre(), (i, v) => i.MergeFrom(IssueTagField.Genre, new[] { v }), isList: true, vocab: VocabField.Genre),
        Text("Tags", Main, i => i.JoinedTags(), (i, v) => i.MergeFrom(IssueTagField.Tags, new[] { v }), isList: true, vocab: VocabField.Tags),
        new(ContentTypeLabel, Main, FieldKind.Enum, IsListField: false,
            i => i.Series?.ContentType.ToString() ?? nameof(ContentType.Unknown),
            (i, v) => { if (i.Series is { } series) series.ContentType = Enum.Parse<ContentType>(v ?? nameof(ContentType.Unknown)); },
            Options: Enum.GetNames<ContentType>()),
        new("Status", Main, FieldKind.Enum, IsListField: false,
            i => i.Series?.Status.ToString() ?? nameof(SeriesStatus.Unknown),
            (i, v) => { if (i.Series is { } series) series.Status = Enum.Parse<SeriesStatus>(v ?? nameof(SeriesStatus.Unknown)); },
            Options: Enum.GetNames<SeriesStatus>()),
        new("Reading Status", Main, FieldKind.Enum, IsListField: false,
            i => i.Series?.ReadingStatus.ToString() ?? nameof(ReadingStatus.Unknown),
            (i, v) => { if (i.Series is { } series) series.ReadingStatus = Enum.Parse<ReadingStatus>(v ?? nameof(ReadingStatus.Unknown)); },
            Options: Enum.GetNames<ReadingStatus>()),
        Text("Publisher", Main, i => i.Publisher, (i, v) => i.Publisher = v, vocab: VocabField.Publisher),
        Text("Imprint", Main, i => i.Imprint, (i, v) => i.Imprint = v, vocab: VocabField.Imprint),
        Text("Format", Main, i => i.Format, (i, v) => i.Format = v,
            autocomplete: FormatSignalCatalog.CeDefaultFormats.Union(SpecialFormatCatalog.KavitaOnlyAdditions, StringComparer.OrdinalIgnoreCase).ToList(),
            vocab: VocabField.Format),
        Text("Book Age", Main, i => i.BookAge, (i, v) => i.BookAge = v,
            autocomplete: Enum.GetValues<ComicAge>().Select(a => ComicAgeCatalog.All[a].CeListLabel).ToArray(),
            vocab: VocabField.BookAge),
        Text("Age Rating", Main, i => i.AgeRating, (i, v) => i.AgeRating = v, vocab: VocabField.AgeRating),
        Text("Language (ISO)", Main, i => i.LanguageISO, (i, v) => i.LanguageISO = LanguageNormalizer.Normalize(v), vocab: VocabField.LanguageIso),
        new("Color Mode", Main, FieldKind.Enum, IsListField: false,
            i => i.ColorMode.ToString(),
            (i, v) => i.ColorMode = Enum.Parse<ColorMode>(v ?? nameof(ColorMode.Unknown)),
            Options: Enum.GetNames<ColorMode>()),
        new("My Rating", Main, FieldKind.Rating, IsListField: false,
            i => i.Rating.HasValue ? ((int)i.Rating.Value).ToString() : null,
            (i, v) => i.Rating = ParseInt(v)),
        new("Community Rating", Main, FieldKind.Rating, IsListField: false,
            i => i.CommunityRating.HasValue ? ((int)i.CommunityRating.Value).ToString() : null,
            (i, v) => i.CommunityRating = ParseInt(v)),

        Text("Writer", Artists, i => i.Writer, (i, v) => i.Writer = v, isList: true, vocab: VocabField.Writer),
        Text("Penciller", Artists, i => i.Penciller, (i, v) => i.Penciller = v, isList: true, vocab: VocabField.Penciller),
        Text("Inker", Artists, i => i.Inker, (i, v) => i.Inker = v, isList: true, vocab: VocabField.Inker),
        Text("Colorist", Artists, i => i.Colorist, (i, v) => i.Colorist = v, isList: true, vocab: VocabField.Colorist),
        Text("Editor", Artists, i => i.Editor, (i, v) => i.Editor = v, isList: true, vocab: VocabField.Editor),
        Text("Cover Artist", Artists, i => i.CoverArtist, (i, v) => i.CoverArtist = v, isList: true, vocab: VocabField.CoverArtist),
        Text("Translator", Artists, i => i.Translator, (i, v) => i.Translator = v, isList: true, vocab: VocabField.Translator),
        Text("Letterer", Artists, i => i.Letterer, (i, v) => i.Letterer = v, isList: true, vocab: VocabField.Letterer),

        Text("Main Character or Team", PlotAndNotes, i => i.MainCharacterOrTeam, (i, v) => i.MainCharacterOrTeam = v, isList: true, vocab: VocabField.MainCharacterOrTeam),
        Text("Characters", PlotAndNotes, i => i.Characters, (i, v) => i.Characters = v, isList: true, vocab: VocabField.Characters),
        Text("Teams", PlotAndNotes, i => i.Teams, (i, v) => i.Teams = v, isList: true, vocab: VocabField.Teams),
        Text("Locations", PlotAndNotes, i => i.Locations, (i, v) => i.Locations = v, isList: true, vocab: VocabField.Locations),
        Text("Web", PlotAndNotes, i => i.Web, (i, v) => i.Web = v),
        Text("Scan Information", PlotAndNotes, i => i.ScanInformation, (i, v) => i.ScanInformation = v),
        Text("Summary", PlotAndNotes, i => i.Summary, (i, v) => i.Summary = v),
        Text("Notes", PlotAndNotes, i => i.Notes, (i, v) => i.Notes = v),
        Text("Review", PlotAndNotes, i => i.Review, (i, v) => i.Review = v),
    };
}
