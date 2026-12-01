using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public static class KeymapLayoutIO
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Entry(string CommandId, string Gesture);

    public static void Export(IInputService input, string filePath)
    {
        var entries = input.Actions.All
            .SelectMany(info => input.GetBindings(info.Action).Select(binding => new Entry(info.Id, binding.ToString())))
            .ToList();
        File.WriteAllText(filePath, JsonSerializer.Serialize(entries, JsonOptions));
    }

    public static int Import(IInputService input, string filePath)
    {
        var rows = LegacyKeyBindingImporter.ReadExportedLayout(File.ReadAllText(filePath));
        int applied = 0;
        foreach (var group in rows.GroupBy(r => r.CommandId))
        {
            if (string.IsNullOrWhiteSpace(group.Key) || input.Actions.Find(group.Key) is not { } info)
            {
                continue;
            }

            var bindings = new List<InputBinding>();
            foreach (var (_, gesture) in group)
            {
                if (TryParseGesture(gesture, out var binding) && !bindings.Contains(binding))
                {
                    bindings.Add(binding);
                }
            }

            if (bindings.Count == 0)
            {
                continue;
            }

            input.SetBindings(info.Action, bindings);
            applied += bindings.Count;
        }

        return applied;
    }

    private static bool TryParseGesture(string text, out InputBinding binding)
    {
        if (InputBinding.TryParse(text, out binding))
        {
            return true;
        }

        try
        {
            binding = InputBinding.FromGesture(KeyGesture.Parse(text));
            return binding.IsDefined;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            binding = default;
            return false;
        }
    }
}
