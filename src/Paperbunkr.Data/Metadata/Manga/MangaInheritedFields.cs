using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public enum MangaFieldKind
{
    Text,

    Credit,

    Tags,
}

public sealed record MangaField(string Key, string Label, MangaFieldKind Kind, IssueTagField? TagField = null);

public static class MangaInheritedFields
{
    public const string Publisher = "Publisher";
    public const string Imprint = "Imprint";
    public const string AgeRating = "AgeRating";
    public const string Genre = "Genre";
    public const string Tags = "Tags";

    public static readonly IReadOnlyList<string> CreditRoles = new[] { "Writer", "Penciller", "Inker", "Colorist", "Letterer", "CoverArtist", "Editor" };

    public static readonly IReadOnlyList<MangaField> All = BuildAll();

    private static IReadOnlyList<MangaField> BuildAll()
    {
        var list = new List<MangaField>
        {
            new(Publisher, "Publisher", MangaFieldKind.Text),
            new(Imprint, "Imprint", MangaFieldKind.Text),
            new(AgeRating, "Age rating", MangaFieldKind.Text),
        };
        list.AddRange(CreditRoles.Select(role => new MangaField(role, role, MangaFieldKind.Credit)));
        list.Add(new MangaField(Genre, "Genres", MangaFieldKind.Tags, IssueTagField.Genre));
        list.Add(new MangaField(Tags, "Tags", MangaFieldKind.Tags, IssueTagField.Tags));
        return list;
    }

    public static MangaField? Find(string key) => All.FirstOrDefault(f => string.Equals(f.Key, key, StringComparison.Ordinal));

    public static bool IsMangaFamily(ContentType contentType) => contentType is ContentType.Manga or ContentType.Manhua or ContentType.Manhwa;

    public static string ComparableIssueValue(Issue issue, MangaField field) => field.Kind switch
    {
        MangaFieldKind.Text => ComparableText(ReadIssueText(issue, field.Key)),
        MangaFieldKind.Credit => ComparableNames(CreatorResolver.ParseNames(ReadIssueText(issue, field.Key))),
        _ => ComparableTags(issue.Tags.Where(t => t.Field == field.TagField).Select(t => (t.Value, t.Category, t.Weight))),
    };

    public static string ComparableSeriesValue(MangaFieldValues values, MangaField field) => field.Kind switch
    {
        MangaFieldKind.Text => ComparableText(values.Text.GetValueOrDefault(field.Key)),
        MangaFieldKind.Credit => ComparableNames(values.Credits.GetValueOrDefault(field.Key) ?? new List<string>()),
        _ => ComparableTags((field.TagField == IssueTagField.Genre ? values.Genres : values.Tags).Select(t => (t.Value, t.Category, t.Weight))),
    };

    public static string? IssueTextFor(MangaFieldValues values, MangaField field) => field.Kind switch
    {
        MangaFieldKind.Text => NullIfBlank(values.Text.GetValueOrDefault(field.Key)),
        MangaFieldKind.Credit => NullIfBlank(string.Join(", ", values.Credits.GetValueOrDefault(field.Key) ?? new List<string>())),
        _ => null,
    };

    public static void WriteToIssue(Issue issue, MangaField field, MangaFieldValues values)
    {
        if (field.Kind == MangaFieldKind.Tags)
        {
            SyncTags(issue, field.TagField!.Value, field.TagField == IssueTagField.Genre ? values.Genres : values.Tags);
            return;
        }

        WriteIssueText(issue, field.Key, IssueTextFor(values, field));
    }

    public static void ReadFromIssue(Issue issue, MangaField field, MangaFieldValues values)
    {
        switch (field.Kind)
        {
            case MangaFieldKind.Text:
                values.Text[field.Key] = NullIfBlank(ReadIssueText(issue, field.Key));
                break;
            case MangaFieldKind.Credit:
                values.Credits[field.Key] = CreatorResolver.ParseNames(ReadIssueText(issue, field.Key)).ToList();
                break;
            default:
                var target = field.TagField == IssueTagField.Genre ? values.Genres : values.Tags;
                target.Clear();
                target.AddRange(issue.Tags.Where(t => t.Field == field.TagField).Select(t => new MangaTagValue(t.Value, t.Category, t.Weight, t.IsSpoiler)));
                break;
        }
    }

    private static string? ReadIssueText(Issue issue, string key) => key switch
    {
        Publisher => issue.Publisher,
        Imprint => issue.Imprint,
        AgeRating => issue.AgeRating,
        "Writer" => issue.Writer,
        "Penciller" => issue.Penciller,
        "Inker" => issue.Inker,
        "Colorist" => issue.Colorist,
        "Letterer" => issue.Letterer,
        "CoverArtist" => issue.CoverArtist,
        "Editor" => issue.Editor,
        _ => null,
    };

    public static void WriteIssueText(Issue issue, string key, string? value)
    {
        switch (key)
        {
            case Publisher: issue.Publisher = value; break;
            case Imprint: issue.Imprint = value; break;
            case AgeRating: issue.AgeRating = value; break;
            case "Writer": issue.Writer = value; break;
            case "Penciller": issue.Penciller = value; break;
            case "Inker": issue.Inker = value; break;
            case "Colorist": issue.Colorist = value; break;
            case "Letterer": issue.Letterer = value; break;
            case "CoverArtist": issue.CoverArtist = value; break;
            case "Editor": issue.Editor = value; break;
        }
    }

    public static void SyncTags(Issue issue, IssueTagField tagField, IReadOnlyList<MangaTagValue> wanted)
    {
        var existing = issue.Tags.Where(t => t.Field == tagField).ToList();
        foreach (var tag in existing.Where(t => !wanted.Any(w => string.Equals(w.Value, t.Value, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            issue.Tags.Remove(tag);
        }

        foreach (var want in wanted)
        {
            var match = existing.FirstOrDefault(t => string.Equals(t.Value, want.Value, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                issue.Tags.Add(new IssueTag { IssueId = issue.Id, Field = tagField, Value = want.Value, Category = want.Category, Weight = want.Weight, IsSpoiler = want.IsSpoiler });
            }
            else
            {
                match.Category = want.Category;
                match.Weight = want.Weight;
                match.IsSpoiler = want.IsSpoiler;
            }
        }
    }

    public static MangaFieldValues ReadFromSeries(Series series)
    {
        var values = new MangaFieldValues();
        values.Text[Publisher] = NullIfBlank(series.Publisher);
        values.Text[Imprint] = NullIfBlank(series.Imprint);
        values.Text[AgeRating] = NullIfBlank(series.AgeRating);

        foreach (string role in CreditRoles)
        {
            values.Credits[role] = series.Credits.Where(c => c.Role == role).OrderBy(c => c.SortOrder).Select(c => c.Name).ToList();
        }

        values.Genres.AddRange(series.SeriesTags.Where(t => t.Field == IssueTagField.Genre).OrderBy(t => t.Id).Select(t => new MangaTagValue(t.Value, t.Category, t.Weight, t.IsSpoiler)));
        values.Tags.AddRange(series.SeriesTags.Where(t => t.Field == IssueTagField.Tags).OrderBy(t => t.Id).Select(t => new MangaTagValue(t.Value, t.Category, t.Weight, t.IsSpoiler)));
        return values;
    }

    public static void WriteToSeries(Series series, MangaFieldValues values, IEnumerable<string> keys)
    {
        foreach (string key in keys)
        {
            var field = Find(key);
            if (field is null)
            {
                continue;
            }

            switch (field.Kind)
            {
                case MangaFieldKind.Text:
                    string? text = NullIfBlank(values.Text.GetValueOrDefault(key));
                    if (key == Publisher) series.Publisher = text;
                    else if (key == Imprint) series.Imprint = text;
                    else if (key == AgeRating) series.AgeRating = text;
                    break;
                case MangaFieldKind.Credit:
                    foreach (var old in series.Credits.Where(c => c.Role == key).ToList())
                    {
                        series.Credits.Remove(old);
                    }

                    int order = 0;
                    foreach (string name in (values.Credits.GetValueOrDefault(key) ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        series.Credits.Add(new SeriesCredit { SeriesId = series.Id, Role = key, Name = name, SortOrder = order++ });
                    }

                    break;
                default:
                    foreach (var old in series.SeriesTags.Where(t => t.Field == field.TagField).ToList())
                    {
                        series.SeriesTags.Remove(old);
                    }

                    foreach (var tag in (field.TagField == IssueTagField.Genre ? values.Genres : values.Tags)
                                 .GroupBy(t => t.Value, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))
                    {
                        series.SeriesTags.Add(new SeriesTag { SeriesId = series.Id, Field = field.TagField!.Value, Value = tag.Value, Category = tag.Category, Weight = tag.Weight, IsSpoiler = tag.IsSpoiler });
                    }

                    break;
            }
        }
    }

    public static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ComparableText(string? value) => NullIfBlank(value)?.ToLowerInvariant() ?? string.Empty;

    private static string ComparableTags(IEnumerable<(string Value, string? Category, IssueTagWeight Weight)> tags) =>
        string.Join("|", tags
            .Where(t => !string.IsNullOrWhiteSpace(t.Value))
            .Select(t => $"{t.Value.Trim().ToLowerInvariant()}~{(t.Category ?? string.Empty).Trim().ToLowerInvariant()}~{(int)t.Weight}")
            .Distinct()
            .OrderBy(s => s, StringComparer.Ordinal));

    private static string ComparableNames(IEnumerable<string> names) =>
        string.Join("|", names.Select(n => n.Trim().ToLowerInvariant()).Where(n => n.Length > 0).Distinct().OrderBy(n => n, StringComparer.Ordinal));
}
