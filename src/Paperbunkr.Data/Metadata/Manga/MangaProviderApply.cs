using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata.Manga;

public sealed record MangaApplyOptions(bool IncludeSpoilerTags = false);

public sealed class MangaApplyResult
{
    public IReadOnlyList<int> ChangedIssueIds { get; init; } = Array.Empty<int>();

    public IReadOnlyList<int> CreditChangedIssueIds { get; init; } = Array.Empty<int>();

    public List<string> Applied { get; } = new();

    public List<string> Offered { get; } = new();

    public List<string> Kept { get; } = new();

    public static MangaApplyResult None => new();

    public string Describe()
    {
        var parts = new List<string>();
        if (Applied.Count > 0) parts.Add("Applied: " + string.Join("; ", Applied) + ".");
        if (Offered.Count > 0) parts.Add("Offered to accept: " + string.Join("; ", Offered) + ".");
        if (Kept.Count > 0) parts.Add("Kept: " + string.Join("; ", Kept) + ".");
        return parts.Count == 0 ? "Nothing needed changing." : string.Join(" ", parts);
    }
}

public static class MangaProviderApply
{
    public static bool IsLocalManga(Series series) =>
        series.RemoteSourceId is null && MangaInheritedFields.IsMangaFamily(series.ContentType);

    public static bool IsConfirmedManga(Series series) => IsLocalManga(series) && series.CanonicalReviewVersion > 0;

    public static MangaApplyResult Apply(PaperbunkrDbContext context, Series series, ExternalMediaMetadata metadata, ExternalMetadataProvider provider, MangaApplyOptions? options = null)
    {
        options ??= new MangaApplyOptions();
        var report = new MangaApplyResult();
        bool confirmed = series.CanonicalReviewVersion > 0;
        var locked = MangaFieldLocks.Parse(series.LockedFields);
        var changedKeys = new List<string>();

        MangaFieldValues values;
        if (confirmed)
        {
            values = MangaInheritedFields.ReadFromSeries(series);
        }
        else
        {
            var chapters = context.Issues.Include(i => i.Tags).Where(i => i.SeriesId == series.Id).AsSplitQuery().ToList();
            values = SeriesCanonicalSeeder.Seed(series, chapters).Values;
        }

        ApplyStatus(context, series, metadata, provider, locked, report);
        ApplyRating(context, series, metadata, provider, report);
        AddAlternateTitles(series, metadata, report);
        ApplyWeightedTags(values, metadata, locked, options, changedKeys, report);

        bool summaryChanged = ApplySummary(context, series, metadata, provider, locked, report);

        var authors = metadata.Authors;
        var artists = metadata.Artists;
        if (authors is null && artists is null && !string.IsNullOrWhiteSpace(metadata.Creator))
        {
            Offer(context, series, MetadataProposalField.Creator, CurrentCredits(values), metadata.Creator, provider, report, "authors and artists");
        }

        FillOrOffer(context, series, values, provider, locked, changedKeys, "Writer", MetadataProposalField.Writer, authors, report);
        FillOrOffer(context, series, values, provider, locked, changedKeys, "Penciller", MetadataProposalField.Penciller, artists, report);

        string? original = metadata.Publishers?.FirstOrDefault(p => string.Equals(p.Type, "Original", StringComparison.OrdinalIgnoreCase))?.Name;
        FillOrOfferText(context, series, values, provider, locked, changedKeys, MangaInheritedFields.Publisher, MetadataProposalField.Publisher, original, report, "publisher");
        FillOrOfferText(context, series, values, provider, locked, changedKeys, MangaInheritedFields.AgeRating, MetadataProposalField.AgeRating, AgeRatingFrom(metadata.ContentRating), report, "age rating");

        if (SuggestedReadingMode(metadata) is ReadingMode suggested && suggested != series.ReadingMode)
        {
            Offer(context, series, MetadataProposalField.ReadingMode, series.ReadingMode.ToString(), suggested.ToString(), provider, report, "reading mode");
        }

        MangaInheritedFields.WriteToSeries(series, values, changedKeys);
        var passedDown = FanOut(context, series, values, changedKeys, additiveTags: !confirmed);
        if (summaryChanged)
        {
            MarkSummaryDependentDirty(context, series);
        }

        var result = new MangaApplyResult { ChangedIssueIds = passedDown.ChangedIssueIds, CreditChangedIssueIds = passedDown.CreditChangedIssueIds };
        result.Applied.AddRange(report.Applied);
        result.Offered.AddRange(report.Offered);
        result.Kept.AddRange(report.Kept);
        return result;
    }

    private static void ApplyStatus(PaperbunkrDbContext context, Series series, ExternalMediaMetadata metadata, ExternalMetadataProvider provider, HashSet<string> locked, MangaApplyResult report)
    {
        if (string.IsNullOrWhiteSpace(metadata.Status))
        {
            return;
        }

        var status = SeriesStatusNormalizer.Normalize(metadata.Status);
        if (status == SeriesStatus.Unknown || status == series.Status)
        {
            return;
        }

        if (locked.Contains(MangaFieldLocks.StatusKey))
        {
            report.Kept.Add($"status ({series.Status}, set by you)");
            return;
        }

        Record(context, series, MetadataProposalField.Status, series.Status.ToString(), status.ToString(), provider);
        series.Status = status;
        report.Applied.Add($"status {status}");
    }

    private static void ApplyRating(PaperbunkrDbContext context, Series series, ExternalMediaMetadata metadata, ExternalMetadataProvider provider, MangaApplyResult report)
    {
        if (StoreRating(context, series.Id, metadata, provider))
        {
            report.Applied.Add($"rating {Math.Round(metadata.Rating!.Value, 1)}/100");
        }
    }

    public static bool StoreRating(PaperbunkrDbContext context, int seriesId, ExternalMediaMetadata metadata, ExternalMetadataProvider provider)
    {
        if (metadata.Rating is not double score || score <= 0)
        {
            return false;
        }

        var existing = context.ExternalRatings.FirstOrDefault(r => r.SeriesId == seriesId && r.Provider == provider);
        if (existing is null)
        {
            context.ExternalRatings.Add(new ExternalRating { SeriesId = seriesId, Provider = provider, Value = (decimal)Math.Round(score, 2), Scale = 100, VoteCount = metadata.RatingVoteCount, RetrievedAt = DateTime.UtcNow });
        }
        else
        {
            existing.Value = (decimal)Math.Round(score, 2);
            existing.Scale = 100;
            existing.VoteCount = metadata.RatingVoteCount ?? existing.VoteCount;
            existing.RetrievedAt = DateTime.UtcNow;
        }

        return true;
    }

    private static void AddAlternateTitles(Series series, ExternalMediaMetadata metadata, MangaApplyResult report)
    {
        int added = 0;
        foreach (string title in metadata.AlternateTitles ?? Array.Empty<string>())
        {
            bool known = string.Equals(series.Name, title, StringComparison.OrdinalIgnoreCase)
                || series.Titles.Any(t => string.Equals(t.Value, title, StringComparison.OrdinalIgnoreCase));
            if (!known)
            {
                series.Titles.Add(new SeriesTitle { SeriesId = series.Id, Value = title, Type = SeriesTitleType.Localized });
                added++;
            }
        }

        if (added > 0)
        {
            report.Applied.Add($"{added} alternate title{(added == 1 ? "" : "s")}");
        }
    }

    private static void ApplyWeightedTags(MangaFieldValues values, ExternalMediaMetadata metadata, HashSet<string> locked, MangaApplyOptions options, List<string> changedKeys, MangaApplyResult report)
    {
        var all = metadata.WeightedTags ?? Array.Empty<ProviderTag>();
        var tags = all.Where(t => options.IncludeSpoilerTags || !t.IsSpoiler).ToList();
        int spoilersSkipped = all.Count - tags.Count;

        if (locked.Contains(MangaInheritedFields.Genre))
        {
            report.Kept.Add("genres (set by you)");
        }
        else
        {
            var incoming = tags.Where(t => t.IsGenre).Select(t => new MangaTagValue(t.Name, "Genre", t.Weight, t.IsSpoiler)).ToList();
            foreach (string flat in metadata.GenreTags ?? Array.Empty<string>())
            {
                if (!incoming.Any(t => string.Equals(t.Value, flat, StringComparison.OrdinalIgnoreCase)))
                {
                    incoming.Add(new MangaTagValue(Capitalize(flat), "Genre", IssueTagWeight.Unset));
                }
            }

            var (added, weighted) = Merge(values.Genres, incoming);
            if (added + weighted > 0)
            {
                changedKeys.Add(MangaInheritedFields.Genre);
                report.Applied.Add($"{Describe(added, weighted, "genre")}");
            }
        }

        if (locked.Contains(MangaInheritedFields.Tags))
        {
            report.Kept.Add("tags (set by you)");
        }
        else
        {
            var incoming = tags.Where(t => !t.IsGenre).Select(t => new MangaTagValue(t.Name, t.Category, t.Weight, t.IsSpoiler)).ToList();
            if (incoming.Count == 0 && metadata.OtherTags is { Count: > 0 } plain)
            {
                incoming = plain.Select(t => new MangaTagValue(t.Value, t.Category, IssueTagWeight.Unset)).ToList();
            }

            var (added, weighted) = Merge(values.Tags, incoming);
            if (added + weighted > 0)
            {
                changedKeys.Add(MangaInheritedFields.Tags);
                report.Applied.Add($"{Describe(added, weighted, "tag")}");
            }
        }

        if (spoilersSkipped > 0)
        {
            report.Kept.Add($"{spoilersSkipped} spoiler tag{(spoilersSkipped == 1 ? "" : "s")} not imported");
        }
    }

    private static string Describe(int added, int weighted, string noun)
    {
        var parts = new List<string>();
        if (added > 0) parts.Add($"{added} new {noun}{(added == 1 ? "" : "s")}");
        if (weighted > 0) parts.Add($"{weighted} detail{(weighted == 1 ? "" : "s")} filled");
        return string.Join(", ", parts);
    }

    private static (int Added, int Weighted) Merge(List<MangaTagValue> target, IEnumerable<MangaTagValue> incoming)
    {
        int added = 0, weighted = 0;
        foreach (var tag in incoming)
        {
            int index = target.FindIndex(t => string.Equals(t.Value, tag.Value, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                target.Add(tag);
                added++;
            }
            else
            {
                var current = target[index];
                var merged = current;
                if (merged.Weight == IssueTagWeight.Unset && tag.Weight != IssueTagWeight.Unset)
                {
                    merged = merged with { Weight = tag.Weight };
                }

                if (tag.IsSpoiler && !merged.IsSpoiler)
                {
                    merged = merged with { IsSpoiler = true };
                }

                if (TagCategoryPath.IsMoreSpecific(tag.Category, merged.Category))
                {
                    merged = merged with { Category = tag.Category };
                }

                if (merged != current)
                {
                    target[index] = merged;
                    weighted++;
                }
            }
        }

        return (added, weighted);
    }

    private static string Capitalize(string value) => value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private static bool ApplySummary(PaperbunkrDbContext context, Series series, ExternalMediaMetadata metadata, ExternalMetadataProvider provider, HashSet<string> locked, MangaApplyResult report)
    {
        if (string.IsNullOrWhiteSpace(metadata.Description))
        {
            return false;
        }

        bool isLocked = locked.Contains(MangaFieldLocks.SummaryKey);
        if (string.IsNullOrWhiteSpace(series.Summary) && !isLocked)
        {
            Record(context, series, MetadataProposalField.Summary, series.Summary, metadata.Description, provider);
            series.Summary = metadata.Description;
            report.Applied.Add("summary");
            return true;
        }

        Offer(context, series, MetadataProposalField.Summary, series.Summary, metadata.Description, provider, report, "summary", isLocked);
        return false;
    }

    private static void FillOrOffer(PaperbunkrDbContext context, Series series, MangaFieldValues values, ExternalMetadataProvider provider, HashSet<string> locked, List<string> changedKeys,
        string key, MetadataProposalField proposalField, IReadOnlyList<string>? names, MangaApplyResult report)
    {
        if (names is not { Count: > 0 })
        {
            return;
        }

        string label = key == "Writer" ? "authors (Writer)" : "artists (Penciller)";
        var current = values.Credits.GetValueOrDefault(key) ?? new List<string>();
        bool isLocked = locked.Contains(key);
        if (current.Count == 0 && !isLocked)
        {
            values.Credits[key] = names.ToList();
            changedKeys.Add(key);
            Record(context, series, proposalField, null, string.Join(", ", names), provider);
            report.Applied.Add($"{label} {string.Join(", ", names)}");
            return;
        }

        var field = MangaInheritedFields.Find(key)!;
        var offered = new MangaFieldValues();
        offered.Credits[key] = names.ToList();
        if (MangaInheritedFields.ComparableSeriesValue(offered, field) != MangaInheritedFields.ComparableSeriesValue(values, field))
        {
            Offer(context, series, proposalField, string.Join(", ", current), string.Join(", ", names), provider, report, label, isLocked);
        }
    }

    private static void FillOrOfferText(PaperbunkrDbContext context, Series series, MangaFieldValues values, ExternalMetadataProvider provider, HashSet<string> locked, List<string> changedKeys,
        string key, MetadataProposalField proposalField, string? proposed, MangaApplyResult report, string label)
    {
        proposed = MangaInheritedFields.NullIfBlank(proposed);
        if (proposed is null)
        {
            return;
        }

        string? current = MangaInheritedFields.NullIfBlank(values.Text.GetValueOrDefault(key));
        bool isLocked = locked.Contains(key);
        if (current is null && !isLocked)
        {
            values.Text[key] = proposed;
            changedKeys.Add(key);
            Record(context, series, proposalField, null, proposed, provider);
            report.Applied.Add($"{label} {proposed}");
            return;
        }

        if (!string.Equals(current, proposed, StringComparison.OrdinalIgnoreCase))
        {
            Offer(context, series, proposalField, current, proposed, provider, report, label, isLocked);
        }
    }

    public static string? AgeRatingFrom(string? contentRating) => contentRating?.Trim().ToLowerInvariant() switch
    {
        "suggestive" => "Teen",
        "erotica" => "Mature 17+",
        "pornographic" => "X18+",
        "adult" => "Adults Only 18+",
        _ => null,
    };

    public static ReadingMode? SuggestedReadingMode(ExternalMediaMetadata metadata)
    {
        string? language = metadata.OriginalLanguage?.Trim().ToLowerInvariant();
        string? type = metadata.PublicationFormat?.Trim().ToLowerInvariant();
        if (type == "manhwa" || language == "ko")
        {
            return ReadingMode.Webtoon;
        }

        if (type == "manga" && (language is null or "ja" or "ja-latn"))
        {
            return ReadingMode.RightToLeft;
        }

        return null;
    }

    private static string CurrentCredits(MangaFieldValues values) =>
        string.Join("; ", MangaInheritedFields.CreditRoles
            .Where(role => (values.Credits.GetValueOrDefault(role)?.Count ?? 0) > 0)
            .Select(role => $"{role}: {string.Join(", ", values.Credits[role])}"));

    private static void Record(PaperbunkrDbContext context, Series series, MetadataProposalField field, string? current, string? proposed, ExternalMetadataProvider provider) =>
        context.MetadataProposals.Add(new MetadataProposal
        {
            SeriesId = series.Id,
            Field = field,
            CurrentValue = current,
            ProposedValue = proposed,
            Source = MetadataProposalSource.MetadataProvider,
            ProviderKey = provider,
            Confidence = 1.0m,
            Status = MetadataProposalStatus.Accepted,
            ResolvedAt = DateTime.UtcNow,
        });

    private static void Offer(PaperbunkrDbContext context, Series series, MetadataProposalField field, string? current, string? proposed, ExternalMetadataProvider provider, MangaApplyResult report, string label, bool isLocked = false)
    {
        if (string.IsNullOrWhiteSpace(proposed) || string.Equals(current?.Trim(), proposed.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        bool dismissed = context.MetadataProposals.Any(p =>
            p.SeriesId == series.Id && p.Field == field && p.ProviderKey == provider && p.ProposedValue == proposed && p.Status == MetadataProposalStatus.Rejected);
        if (dismissed)
        {
            return;
        }

        bool waiting = context.MetadataProposals.Any(p =>
            p.SeriesId == series.Id && p.Field == field && p.ProviderKey == provider && p.ProposedValue == proposed && p.Status == MetadataProposalStatus.Pending);
        if (!waiting)
        {
            context.MetadataProposals.Add(new MetadataProposal
            {
                SeriesId = series.Id,
                Field = field,
                CurrentValue = current,
                ProposedValue = proposed,
                Source = MetadataProposalSource.MetadataProvider,
                ProviderKey = provider,
                Confidence = 1.0m,
                Status = MetadataProposalStatus.Pending,
            });
        }

        report.Offered.Add(isLocked ? $"{label} (you set this, so it is only offered)" : label);
    }

    private static MangaApplyResult FanOut(PaperbunkrDbContext context, Series series, MangaFieldValues values, IReadOnlyCollection<string> keys, bool additiveTags)
    {
        if (keys.Count == 0)
        {
            return MangaApplyResult.None;
        }

        var issues = context.Issues.Include(i => i.Tags).Include(i => i.FieldOverrides).Where(i => i.SeriesId == series.Id).AsSplitQuery().ToList();
        var snapshotted = context.IssueMetadataSnapshots.Where(s => s.Issue!.SeriesId == series.Id).Select(s => s.IssueId).ToHashSet();
        var changed = new List<int>();
        var credit = new List<int>();

        foreach (var issue in issues)
        {
            bool written = false;
            foreach (string key in keys.Where(k => !issue.FieldOverrides.Any(o => o.FieldKey == k)))
            {
                var field = MangaInheritedFields.Find(key)!;
                bool isTag = field.Kind == MangaFieldKind.Tags;
                if (isTag ? TagsMatch(issue, field, values, additiveTags) : MangaInheritedFields.ComparableIssueValue(issue, field) == MangaInheritedFields.ComparableSeriesValue(values, field))
                {
                    continue;
                }

                if (snapshotted.Add(issue.Id))
                {
                    context.IssueMetadataSnapshots.Add(new IssueMetadataSnapshot { IssueId = issue.Id, FieldsJson = MangaIssueSnapshots.Serialize(issue), TakenUtc = DateTime.UtcNow });
                }

                if (isTag && additiveTags)
                {
                    AddTags(issue, field, values);
                }
                else
                {
                    MangaInheritedFields.WriteToIssue(issue, field, values);
                }

                written = true;
                if (field.Kind == MangaFieldKind.Credit)
                {
                    credit.Add(issue.Id);
                }
            }

            if (written)
            {
                changed.Add(issue.Id);
                if (series.EmbeddedSyncEnabled)
                {
                    issue.EmbeddedDirty = true;
                }
            }
        }

        return new MangaApplyResult { ChangedIssueIds = changed, CreditChangedIssueIds = credit.Distinct().ToList() };
    }

    private static bool TagsMatch(Issue issue, MangaField field, MangaFieldValues values, bool additive)
    {
        var wanted = field.TagField == IssueTagField.Genre ? values.Genres : values.Tags;
        var have = issue.Tags.Where(t => t.Field == field.TagField).ToList();
        bool containsAll = wanted.All(w => have.Any(h => string.Equals(h.Value, w.Value, StringComparison.OrdinalIgnoreCase) && h.Weight == w.Weight && h.IsSpoiler == w.IsSpoiler
            && (additive || string.Equals(h.Category ?? string.Empty, w.Category ?? string.Empty, StringComparison.Ordinal))));
        return additive ? containsAll : containsAll && have.Count == wanted.Count;
    }

    private static void AddTags(Issue issue, MangaField field, MangaFieldValues values)
    {
        foreach (var tag in field.TagField == IssueTagField.Genre ? values.Genres : values.Tags)
        {
            var existing = issue.Tags.FirstOrDefault(t => t.Field == field.TagField && string.Equals(t.Value, tag.Value, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                issue.Tags.Add(new IssueTag { IssueId = issue.Id, Field = field.TagField!.Value, Value = tag.Value, Category = tag.Category, Weight = tag.Weight, IsSpoiler = tag.IsSpoiler });
            }
            else
            {
                if (existing.Weight == IssueTagWeight.Unset && tag.Weight != IssueTagWeight.Unset)
                {
                    existing.Weight = tag.Weight;
                }

                existing.IsSpoiler |= tag.IsSpoiler;
                if (TagCategoryPath.IsMoreSpecific(tag.Category, existing.Category))
                {
                    existing.Category = tag.Category;
                }
            }
        }
    }

    public static void MarkSummaryDependentDirty(PaperbunkrDbContext context, Series series)
    {
        if (!series.EmbeddedSyncEnabled)
        {
            return;
        }

        foreach (var issue in context.Issues.Where(i => i.SeriesId == series.Id && (i.Summary == null || i.Summary == "")))
        {
            issue.EmbeddedDirty = true;
        }
    }
}
