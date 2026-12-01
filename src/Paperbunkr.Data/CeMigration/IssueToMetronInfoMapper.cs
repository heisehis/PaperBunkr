using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.CeMigration;

public static class IssueToMetronInfoMapper
{
    public static void Apply(Issue issue, MetronInfo target, MetronIdContext ids)
    {
        ApplyIds(issue, target, ids);
        ApplyPublisher(issue, target, ids);
        ApplySeries(issue, target, ids);

        target.Number = NullIfEmpty(issue.EffectiveNumber());
        target.AlternativeNumber = NullIfEmpty(issue.AlternateNumber);
        target.Summary = NullIfEmpty(issue.Summary);
        target.Notes = NullIfEmpty(issue.Notes);

        if (NullIfEmpty(issue.EffectiveTitle()) is { } title)
        {
            if (target.Stories.Count == 0)
            {
                target.Stories.Add(new ResourceType { Value = title });
            }
            else if (!string.Equals(target.Stories[0].Value, title, StringComparison.Ordinal))
            {
                target.Stories[0] = new ResourceType { Value = title };
            }
        }

        if (issue.EffectiveYear() is int year and > 0 and < 10000 && issue.Month is int month and >= 1 and <= 12)
        {
            int day = issue.Day is int d && d >= 1 && d <= DateTime.DaysInMonth(year, month) ? d : 1;
            target.CoverDate = new DateTime(year, month, day);
            target.CoverDateSpecified = true;
        }
        else
        {
            target.CoverDateSpecified = false;
        }

        if (issue.PageCount is int pageCount && pageCount > 0)
        {
            target.PageCount = pageCount;
        }

        Replace(target.Genres, TagValues(issue, IssueTagField.Genre).Select(g => new GenreType { Value = g }));
        Replace(target.Tags, TagValues(issue, IssueTagField.Tags).Select(t => new ResourceType { Value = t }));
        Replace(target.Arcs, Arcs(issue));
        Replace(target.Characters, Resources(issue.Characters, IdsFor(ids, ids.CharacterIds, target.Characters)));
        Replace(target.Teams, Resources(issue.Teams, IdsFor(ids, ids.TeamIds, target.Teams)));
        Replace(target.Locations, Resources(issue.Locations, IdsFor(ids, ids.LocationIds, target.Locations)));
        Replace(target.Credits, Credits(issue, IdsFor(ids, ids.CreatorIds, target.Credits.Select(c => c.Creator).Where(c => c is not null))));

        string? isbn = NullIfEmpty(issue.ISBN);
        string? upc = NullIfEmpty(issue.Upc);
        target.Gtin = isbn is null && upc is null ? null : new GtinType { Isbn = isbn, Upc = upc };

        target.AgeRating = MapAgeRating(issue.AgeRating);

        target.CommunityRating = issue.CommunityRating is float rating and > 0f and <= 5f
            ? new CommunityRatingType
            {
                AverageRating = Math.Round((decimal)rating, 2),
                RatingCount = issue.CommunityRatingCount ?? 0,
                RatingCountSpecified = issue.CommunityRatingCount is > 0,
            }
            : null;

        if (NullIfEmpty(issue.Web) is { } web)
        {
            Replace(target.UrLs, web
                .Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(url => new UrlType { Value = url }));
        }

        KeepOnePrimaryUrl(target);

        target.LastModifiedSpecified = false;
    }

    private static void ApplyIds(Issue issue, MetronInfo target, MetronIdContext ids)
    {
        var list = new List<IdType>();
        foreach (var (provider, value) in ids.IssueIds.OrderBy(pair => pair.Key))
        {
            bool primary = ids.Primary == provider;
            list.Add(new IdType
            {
                Source = provider == ComicProvider.Metron ? InformationSource.Metron : InformationSource.ComicVine,
                Value = value,
                Primary = primary,
                PrimarySpecified = primary,
            });
        }

        if (issue.GcdIssueId is int gcdId)
        {
            list.Add(new IdType { Source = InformationSource.GrandComicsDatabase, Value = gcdId.ToString(CultureInfo.InvariantCulture) });
        }

        var ours = list.Select(id => id.Source).ToHashSet();
        foreach (var foreign in target.Ids.Where(id => !ours.Contains(id.Source)).ToList())
        {
            if (ids.Primary is not null)
            {
                foreign.Primary = false;
                foreign.PrimarySpecified = false;
            }

            list.Add(foreign);
        }

        Replace(target.Ids, list);
    }

    private static void ApplyPublisher(Issue issue, MetronInfo target, MetronIdContext ids)
    {
        if (NullIfEmpty(issue.Publisher) is not { } publisher)
        {
            target.Publisher = null;
            return;
        }

        target.Publisher ??= new PublisherType();
        bool samePublisher = string.Equals(target.Publisher.Name, publisher, StringComparison.OrdinalIgnoreCase);
        target.Publisher.Name = publisher;
        target.Publisher.Id = ids.Primary is null && samePublisher ? target.Publisher.Id : ids.PublisherId;
        target.Publisher.Imprint = NullIfEmpty(issue.Imprint) is { } imprint ? new ResourceType { Value = imprint } : null;
    }

    private static void ApplySeries(Issue issue, MetronInfo target, MetronIdContext ids)
    {
        target.Series ??= new SeriesType();

        string seriesName = NullIfEmpty(issue.Series?.Name) ?? target.Series.Name ?? string.Empty;
        bool sameSeries = string.Equals(target.Series.Name, seriesName, StringComparison.OrdinalIgnoreCase);
        target.Series.Name = seriesName;
        target.Series.Id = ids.Primary is null && sameSeries ? target.Series.Id : ids.SeriesId;

        if (NullIfEmpty(issue.Series?.SortName) is { } sortName)
        {
            target.Series.SortName = sortName;
        }

        if (int.TryParse(issue.EffectiveVolume(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int volume) && volume >= 0)
        {
            target.Series.Volume = volume;
            target.Series.VolumeSpecified = true;
        }
        else
        {
            target.Series.VolumeSpecified = false;
        }

        if (issue.EffectiveCount() is int count and > 0)
        {
            target.Series.IssueCount = count;
            target.Series.IssueCountSpecified = true;
        }
        else
        {
            target.Series.IssueCountSpecified = false;
        }

        if (MapFormat(issue.EffectiveFormat()) is { } format)
        {
            target.Series.Format = format;
            target.Series.FormatSpecified = true;
        }
        else
        {
            target.Series.FormatSpecified = false;
        }

        string? language = issue.LanguageISO?.Trim().ToLowerInvariant();
        if (language is { Length: 2 } && language.All(c => c is >= 'a' and <= 'z'))
        {
            target.Series.Lang = language;
        }
    }

    private static IEnumerable<ArcType> Arcs(Issue issue)
    {
        string[] names = SplitList(issue.StoryArc);
        string[] numbers = (issue.StoryArcNumber ?? string.Empty).Split(',');
        for (int i = 0; i < names.Length; i++)
        {
            var arc = new ArcType { Name = names[i] };
            if (i < numbers.Length && int.TryParse(numbers[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && number > 0)
            {
                arc.Number = number;
                arc.NumberSpecified = true;
            }

            yield return arc;
        }
    }

    private static IReadOnlyDictionary<string, string> IdsFor(MetronIdContext ids, IReadOnlyDictionary<string, string> ours, IEnumerable<ResourceType> existing)
    {
        if (ids.Primary is not null)
        {
            return ours;
        }

        var kept = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in existing)
        {
            if (!string.IsNullOrWhiteSpace(resource.Value) && !string.IsNullOrWhiteSpace(resource.Id))
            {
                kept[resource.Value.Trim()] = resource.Id;
            }
        }

        return kept;
    }

    private static IEnumerable<ResourceType> Resources(string? names, IReadOnlyDictionary<string, string> idsByName) =>
        CharacterResolver.ParseNames(names).Select(name => new ResourceType
        {
            Value = name,
            Id = idsByName.TryGetValue(name, out string? id) ? id : null,
        });

    private static IEnumerable<CreditType> Credits(Issue issue, IReadOnlyDictionary<string, string> creatorIds)
    {
        var fields = new (string? Names, RoleValues Role)[]
        {
            (issue.Writer, RoleValues.Writer),
            (issue.Penciller, RoleValues.Penciller),
            (issue.Inker, RoleValues.Inker),
            (issue.Colorist, RoleValues.Colorist),
            (issue.Letterer, RoleValues.Letterer),
            (issue.CoverArtist, RoleValues.Cover),
            (issue.Editor, RoleValues.Editor),
            (issue.Translator, RoleValues.Translator),
        };

        var credits = new List<CreditType>();
        var byName = new Dictionary<string, CreditType>(StringComparer.OrdinalIgnoreCase);
        foreach (var (names, role) in fields)
        {
            foreach (string name in CharacterResolver.ParseNames(names))
            {
                if (!byName.TryGetValue(name, out var credit))
                {
                    credit = new CreditType
                    {
                        Creator = new ResourceType { Value = name, Id = creatorIds.TryGetValue(name, out string? id) ? id : null },
                    };
                    byName[name] = credit;
                    credits.Add(credit);
                }

                credit.Roles.Add(new RoleType { Value = role });
            }
        }

        return credits;
    }

    private static void KeepOnePrimaryUrl(MetronInfo target)
    {
        bool seen = false;
        foreach (var url in target.UrLs)
        {
            if (url.PrimarySpecified && url.Primary)
            {
                if (seen)
                {
                    url.Primary = false;
                    url.PrimarySpecified = false;
                }

                seen = true;
            }
        }
    }

    internal static FormatType? MapFormat(string? format) => format?.Trim().ToLowerInvariant() switch
    {
        "annual" => FormatType.Annual,
        "digital chapter" or "digital" => FormatType.DigitalChapter,
        "graphic novel" or "gn" or "ogn" => FormatType.GraphicNovel,
        "hardcover" or "hc" => FormatType.Hardcover,
        "limited series" or "mini-series" or "maxi-series" => FormatType.LimitedSeries,
        "omnibus" => FormatType.Omnibus,
        "one-shot" or "one shot" or "oneshot" => FormatType.OneShot,
        "single issue" or "series" => FormatType.SingleIssue,
        "trade paperback" or "tpb" or "trade" => FormatType.TradePaperback,
        _ => null,
    };

    internal static AgeRatingType MapAgeRating(string? ageRating) => ageRating?.Trim().ToLowerInvariant() switch
    {
        "everyone" or "all ages" or "early childhood" or "g" or "kids to adults" or "everyone 10+" => AgeRatingType.Everyone,
        "teen" or "pg" or "t" or "13+" => AgeRatingType.Teen,
        "teen plus" or "t+" or "15+" or "ma15+" => AgeRatingType.TeenPlus,
        "mature" or "mature 17+" or "m" or "17+" => AgeRatingType.Mature,
        "explicit" or "r18+" => AgeRatingType.Explicit,
        "adult" or "adults only 18+" or "x18+" => AgeRatingType.Adult,
        _ => AgeRatingType.Unknown,
    };

    private static IEnumerable<string> TagValues(Issue issue, IssueTagField field) =>
        issue.Tags
            .Where(t => t.Field == field && !string.IsNullOrWhiteSpace(t.Value))
            .Select(t => t.Value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string[] SplitList(string? text) =>
        (text ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void Replace<T>(System.Collections.ObjectModel.Collection<T> collection, IEnumerable<T> items)
    {
        var list = items.ToList();
        collection.Clear();
        foreach (var item in list)
        {
            collection.Add(item);
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
