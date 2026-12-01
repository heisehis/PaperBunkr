using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class SeriesContentTypeEditor
{
    public static bool IsGuess(ContentTypeSource source) =>
        source is ContentTypeSource.Unset or ContentTypeSource.Embedded or ContentTypeSource.Language or ContentTypeSource.Publisher;

    public static void SetManual(Series series, ContentType type)
    {
        series.ContentType = type;
        series.ContentTypeSource = ContentTypeSource.Manual;
        series.ContentTypeLocked = true;
        ClearAuto(series);
    }

    public static bool SetGuess(Series series, ContentType type, ReadingMode readingMode, ContentTypeSource source)
    {
        if (series.ContentTypeLocked)
        {
            return false;
        }

        series.ContentType = type;
        series.ReadingMode = readingMode;
        series.ContentTypeSource = source;
        series.ContentTypeConfidence = null;
        return true;
    }

    public static void ApplyAuto(Series series, ContentType type, double confidence, string? evidenceJson, DateTime nowUtc)
    {
        series.PreviousContentType = series.ContentType;
        series.PreviousReadingMode = series.ReadingMode;
        series.ContentType = type;
        series.ReadingMode = ReadingModeAfter(series.ReadingMode, type);
        series.ContentTypeSource = ContentTypeSource.Provider;
        series.ContentTypeConfidence = confidence;
        series.ContentTypeEvidence = evidenceJson;
        series.ContentTypeAutoAppliedUtc = nowUtc;
        series.ContentTypeSuggestion = null;
        series.ContentTypeCheck = ContentTypeCheck.Matched;
        series.ContentTypeCheckedUtc = nowUtc;
    }

    public static void Queue(Series series, ContentType suggestion, double confidence, string? evidenceJson, DateTime nowUtc)
    {
        series.ContentTypeSuggestion = suggestion;
        series.ContentTypeConfidence = confidence;
        series.ContentTypeEvidence = evidenceJson;
        series.ContentTypeCheck = ContentTypeCheck.Matched;
        series.ContentTypeCheckedUtc = nowUtc;
    }

    public static void MarkNoMatch(Series series, DateTime nowUtc)
    {
        series.ContentTypeSuggestion = null;
        series.ContentTypeCheck = ContentTypeCheck.NoMatch;
        series.ContentTypeCheckedUtc = nowUtc;
    }

    public static bool AcceptSuggestion(Series series)
    {
        if (series.ContentTypeSuggestion is not ContentType suggestion)
        {
            return false;
        }

        series.ContentTypeAutoAppliedUtc = null;
        series.PreviousContentType = null;
        series.PreviousReadingMode = null;
        series.ContentType = suggestion;
        series.ReadingMode = ReadingModeAfter(series.ReadingMode, suggestion);
        series.ContentTypeSource = ContentTypeSource.Manual;
        series.ContentTypeLocked = true;
        series.ContentTypeSuggestion = null;
        return true;
    }

    public static void Keep(Series series)
    {
        series.ContentTypeSource = ContentTypeSource.Manual;
        series.ContentTypeLocked = true;
        ClearAuto(series);
    }

    public static void Skip(Series series, DateTime nowUtc)
    {
        series.ContentTypeLocked = true;
        series.ContentTypeCheck = ContentTypeCheck.Skipped;
        series.ContentTypeCheckedUtc = nowUtc;
        ClearAuto(series);
    }

    public static bool Undo(Series series)
    {
        if (series.PreviousContentType is not ContentType previous)
        {
            return false;
        }

        series.ContentType = previous;
        series.ReadingMode = series.PreviousReadingMode ?? series.ReadingMode;
        series.ContentTypeSource = ContentTypeSource.Manual;
        series.ContentTypeLocked = true;
        ClearAuto(series);
        return true;
    }

    public static int RecheckPublisherClassified(PaperbunkrDbContext context)
    {
        var candidates = context.Series
            .Where(s => s.RemoteSourceId == null
                && (s.ContentTypeSource == ContentTypeSource.Existing || s.ContentTypeSource == ContentTypeSource.Publisher)
                && s.ContentType != ContentType.Unknown)
            .Include(s => s.Issues)
            .ToList();

        int changed = 0;
        foreach (var series in candidates)
        {
            bool publisherSaysSo = series.Issues.Any(i =>
                PublisherContentTypeClassifier.TryClassify(i.Publisher, out var type, out _) && type == series.ContentType);
            if (!publisherSaysSo)
            {
                continue;
            }

            series.ContentTypeLocked = false;
            series.ContentTypeSource = ContentTypeSource.Publisher;
            series.ContentTypeCheck = ContentTypeCheck.None;
            series.ContentTypeCheckedUtc = null;
            series.ContentTypeSuggestion = null;
            changed++;
        }

        if (changed > 0)
        {
            context.SaveChanges();
        }

        return changed;
    }

    public static ReadingMode ReadingModeAfter(ReadingMode current, ContentType type) =>
        current == ReadingMode.LeftToRight ? ProviderContentTypeMapper.ReadingModeFor(type) : current;

    private static void ClearAuto(Series series)
    {
        series.ContentTypeSuggestion = null;
        series.ContentTypeConfidence = null;
        series.ContentTypeEvidence = null;
        series.PreviousContentType = null;
        series.PreviousReadingMode = null;
        series.ContentTypeAutoAppliedUtc = null;
    }
}
