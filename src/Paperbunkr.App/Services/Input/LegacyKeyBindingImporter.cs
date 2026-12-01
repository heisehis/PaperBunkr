using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Input;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services.Input;

public static class LegacyKeyBindingImporter
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record ExportedBinding(string CommandId, string Gesture);

    public static IReadOnlyList<(string CommandId, string Gesture)> ReadDatabaseRows(Func<PaperbunkrDbContext> contextFactory)
    {
        using var context = contextFactory();
        return context.KeyBindings.AsEnumerable().Select(k => (k.CommandId, k.Key)).ToList();
    }

    public static IReadOnlyList<(string CommandId, string Gesture)> ReadExportedLayout(string json)
    {
        List<ExportedBinding>? entries;
        try
        {
            entries = JsonSerializer.Deserialize<List<ExportedBinding>>(json, JsonOptions);
        }
        catch (JsonException)
        {
            entries = null;
        }

        return entries is null
            ? throw new InvalidDataException("The file is not a keyboard shortcut layout.")
            : entries.Where(e => e is not null && !string.IsNullOrEmpty(e.CommandId)).Select(e => (e.CommandId, e.Gesture ?? string.Empty)).ToList();
    }

    public static int Apply(KeymapConfig config, IInputActionCatalog catalog, IEnumerable<(string CommandId, string Gesture)> rows)
    {
        int applied = 0;
        foreach (var group in rows.GroupBy(r => r.CommandId))
        {
            if (string.IsNullOrWhiteSpace(group.Key) || catalog.Find(group.Key) is not { } info)
            {
                continue;
            }

            var bindings = new List<InputBinding>();
            foreach (var (_, gesture) in group)
            {
                try
                {
                    var binding = InputBinding.FromGesture(KeyGesture.Parse(gesture));
                    if (binding.IsDefined && !bindings.Contains(binding))
                    {
                        bindings.Add(binding);
                        applied++;
                    }
                }
                catch (Exception ex) when (ex is ArgumentException or FormatException)
                {
                }
            }

            if (bindings.Count == 0)
            {
                continue;
            }

            if (bindings.SequenceEqual(info.Defaults))
            {
                config.Overrides.Remove(info.Id);
            }
            else
            {
                config.Overrides[info.Id] = bindings.Select(b => b.ToString()).ToList();
            }
        }

        return applied;
    }

    public static int ImportOnce(InputService service, Func<PaperbunkrDbContext> contextFactory)
    {
        if (service.Config.LegacyBindingsImported)
        {
            return 0;
        }

        IReadOnlyList<(string CommandId, string Gesture)> rows;
        try
        {
            rows = ReadDatabaseRows(contextFactory);
        }
        catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return 0;
        }

        int applied = Apply(service.Config, service.Actions, rows);
        service.Config.LegacyBindingsImported = true;
        service.SaveConfig();
        return applied;
    }
}
