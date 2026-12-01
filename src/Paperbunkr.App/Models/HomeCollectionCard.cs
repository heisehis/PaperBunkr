using System.Collections.Generic;
using System.Linq;
using System.IO;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed class HomeCollectionCard
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public required int Count { get; init; }

    public string? AccentColor { get; init; }

    public required IBrush CoverBrush { get; init; }

    public Bitmap? CoverImage { get; init; }

    public IReadOnlyList<IImage?>? MosaicCovers { get; init; }

    public bool HasMosaic => MosaicCovers is not null;

    public IReadOnlyList<IImage?>? FanCovers { get; init; }

    public double? RingFraction { get; init; }

    public bool IsHero { get; set; }

    public int? ContinueIssueId { get; set; }

    public string? ContinueLabel { get; set; }

    public bool HasContinue => ContinueIssueId is not null;

    public string? RingText { get; init; }

    public static HomeCollectionCard FromCollection(
        Collection collection,
        CollectionCoverHint hint,
        IReadOnlyList<CollectionMember>? members = null,
        CollectionProgress? progress = null)
    {
        IBrush coverBrush = SeriesCardSample.CoverBrushFor(collection.Name);
        Bitmap? coverImage = null;

        if (hint.ManualPath is { } path && File.Exists(path))
        {
            try
            {
                coverImage = new Bitmap(path);
            }
            catch
            {
                coverImage = null;
            }
        }
        else if (hint.FirstMember is { } member)
        {
            var tile = LibraryTile.FromMember(member);
            coverBrush = tile.CoverBrush;
            coverImage = tile.CoverImage ?? (tile.CoverKey is string coverKey ? CoverImageCache.Get(coverKey) : null);
        }

        var style = hint.ManualPath is null ? collection.CoverStyle : CollectionCoverStyle.Single;
        var (mosaic, fan) = BuildStyled(style, hint.FirstMember, members);

        return new HomeCollectionCard
        {
            Id = collection.Id,
            Name = collection.Name,
            Count = collection.Items.Count,
            AccentColor = collection.AccentColor,
            CoverBrush = coverBrush,
            CoverImage = coverImage,
            MosaicCovers = mosaic,
            FanCovers = fan,
            RingFraction = progress is { Total: > 0 } p ? p.Fraction : null,
            RingText = progress is { Total: > 0 } q ? $"{System.Math.Round(q.Fraction * 100):0}% read ({q.Read} of {q.Total})" : null,
        };
    }

    internal static (IReadOnlyList<IImage?>? Mosaic, IReadOnlyList<IImage?>? Fan) BuildStyled(
        CollectionCoverStyle style, CollectionMember? lead, IReadOnlyList<CollectionMember>? members)
    {
        if (style == CollectionCoverStyle.Single || members is null)
        {
            return (null, null);
        }

        var ordered = new List<CollectionMember>(members.Count);
        if (lead is not null)
        {
            ordered.Add(lead);
        }

        ordered.AddRange(members.Where(m => lead is null || !ReferenceEquals(m, lead)));

        var imagesByKey = new Dictionary<string, IImage?>();
        var keys = new List<string>();
        foreach (var member in ordered)
        {
            var tile = LibraryTile.FromMember(member);
            if (tile.CoverKey is not string key || imagesByKey.ContainsKey(key))
            {
                continue;
            }

            imagesByKey[key] = tile.CoverImage ?? CoverImageCache.Get(key);
            keys.Add(key);
            if (keys.Count == 4)
            {
                break;
            }
        }

        if (style == CollectionCoverStyle.Fan)
        {
            return keys.Count >= 2 ? (null, keys.Take(3).Select(k => imagesByKey[k]).ToList()) : (null, null);
        }

        var picked = ReadingListCoverMosaic.PickCoverKeys(keys);
        return picked.Count == 4 ? (picked.Select(k => imagesByKey[k]).ToList(), null) : (null, null);
    }
}
