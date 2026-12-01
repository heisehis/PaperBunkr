using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class EntityChipImages
{
    public static event Action? Changed;

    public static void RaiseChanged()
    {
        if (Changed is null)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Changed?.Invoke();
        }
        else
        {
            Dispatcher.UIThread.Post(() => Changed?.Invoke());
        }
    }

    public static string? Get(ComicMetadataEntityKind kind, string name) =>
        Resolve(new[] { (kind, name) }).TryGetValue(Key(kind, name), out var path) ? path : null;

    public static IReadOnlyDictionary<string, string> Resolve(IEnumerable<(ComicMetadataEntityKind Kind, string Name)> wanted)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var byKind = wanted.Where(w => w.Kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Creator or ComicMetadataEntityKind.Location)
            .GroupBy(w => w.Kind).ToList();
        if (byKind.Count == 0)
        {
            return result;
        }

        using var context = PaperbunkrDb.CreateContext();
        foreach (var group in byKind)
        {
            var withImages = group.Key switch
            {
                ComicMetadataEntityKind.Character => context.Characters.Where(e => e.ImageUrl != null || e.CustomImagePath != null)
                    .Select(e => new { e.Name, e.ImageUrl, e.CustomImagePath }).ToList(),
                ComicMetadataEntityKind.Team => context.Teams.Where(e => e.ImageUrl != null || e.CustomImagePath != null)
                    .Select(e => new { e.Name, e.ImageUrl, e.CustomImagePath }).ToList(),
                ComicMetadataEntityKind.Location => context.Locations.Where(e => e.ImageUrl != null || e.CustomImagePath != null)
                    .Select(e => new { e.Name, e.ImageUrl, e.CustomImagePath }).ToList(),
                _ => context.Creators.Where(e => e.ImageUrl != null || e.CustomImagePath != null)
                    .Select(e => new { e.Name, e.ImageUrl, e.CustomImagePath }).ToList(),
            };
            var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in withImages)
            {
                string? path = EntityImageCache.HasCustomImage(row.CustomImagePath) ? EntityImageCache.CustomPath(row.CustomImagePath!)
                    : EntityImageCache.HasProviderImage(row.ImageUrl) ? EntityImageCache.ProviderPath(row.ImageUrl!)
                    : null;
                if (path is not null)
                {
                    byName.TryAdd(row.Name.Trim(), path);
                }
            }

            foreach (var (kind, name) in group)
            {
                if (byName.TryGetValue(name.Trim(), out var path))
                {
                    result[Key(kind, name)] = path;
                }
            }
        }

        return result;
    }

    public static string Key(ComicMetadataEntityKind kind, string name) => $"{(int)kind}|{name.Trim().ToUpperInvariant()}";

    public static Task FillAsync(IReadOnlyList<TagPillViewModel> chips)
    {
        var entityChips = chips.Where(c => c.EntityKind is not null).ToList();
        if (entityChips.Count == 0)
        {
            return Task.CompletedTask;
        }

        var wanted = entityChips.Select(c => (c.EntityKind!.Value, c.Value)).Distinct().ToList();
        return Task.Run(() =>
        {
            IReadOnlyDictionary<string, string> paths;
            try
            {
                paths = Resolve(wanted);
            }
            catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or InvalidOperationException)
            {
                return;
            }

            Dispatcher.UIThread.Post(() =>
            {
                foreach (var chip in entityChips)
                {
                    chip.ImagePath = paths.TryGetValue(Key(chip.EntityKind!.Value, chip.Value), out var path) ? path : null;
                }
            });
        });
    }
}
