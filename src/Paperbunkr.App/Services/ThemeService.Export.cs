using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Runtime;

namespace Paperbunkr.App.Services;

public partial class ThemeService
{
    private const long MaxCustomizationsBytes = 1024 * 1024;

    private static readonly JsonSerializerOptions ExportJsonOptions = new() { WriteIndented = true };

    public bool ExportThemePackage(string themeKey, string destinationPath, out string? error)
    {
        error = null;
        if (!_catalog.TryFind(themeKey, out var document, out _))
        {
            error = "That theme could not be found.";
            return false;
        }

        var files = _catalog.ListFiles(document.Key);
        if (!files.Contains("theme.json", StringComparer.OrdinalIgnoreCase))
        {
            error = "That theme has no theme.json to export.";
            return false;
        }

        string temp = destinationPath + ".tmp";
        try
        {
            string? directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var output = File.Create(temp))
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create))
            {
                foreach (string file in files)
                {
                    using var source = _catalog.OpenAsset(document.Key, file);
                    if (source is null)
                    {
                        continue;
                    }

                    using var entry = archive.CreateEntry(file, CompressionLevel.Optimal).Open();
                    source.CopyTo(entry);
                }
            }

            File.Move(temp, destinationPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidDataException)
        {
            TryDelete(temp);
            error = "The theme could not be exported: " + ex.Message;
            return false;
        }
    }

    public bool ExportCustomizations(string destinationPath, out string? error)
    {
        error = null;
        try
        {
            var root = ThemeOverrideSerializer.Serialize(_overrideStore.Load());
            using (var context = _contextFactory())
            {
                root[PersonalizationSnapshot.BlockName] = PersonalizationSnapshot.From(context.GetOrCreateAppSettings()).ToJson();
            }

            File.WriteAllText(destinationPath, root.ToJsonString(ExportJsonOptions));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = "Your customizations could not be exported: " + ex.Message;
            return false;
        }
    }

    public bool ImportCustomizations(string sourcePath, out string? error) => ImportCustomizations(sourcePath, out error, out _);

    public bool ImportCustomizations(string sourcePath, out string? error, out string? note)
    {
        note = null;
        error = null;
        try
        {
            var info = new FileInfo(sourcePath);
            if (!info.Exists)
            {
                error = "That file could not be found.";
                return false;
            }

            if (info.Length > MaxCustomizationsBytes)
            {
                error = "That file is too large to be a customizations file.";
                return false;
            }

            if (JsonNode.Parse(File.ReadAllText(sourcePath)) is not JsonObject root || ThemeOverrideSerializer.Deserialize(root) is not { } overrides)
            {
                error = "That file is not a Paperbunkr customizations file, or it was written by a newer version.";
                return false;
            }

            _overrideStore.Save(overrides);
            RefreshAfterOverrideChange();

            switch (PersonalizationSnapshot.TryRead(root, out var look))
            {
                case PersonalizationSnapshot.ReadResult.Read:
                    ApplySnapshot(look!);
                    break;
                case PersonalizationSnapshot.ReadResult.NewerFormat:
                    note = "Your Personalize settings in that file were skipped: it was written by a newer version.";
                    break;
            }

            return true;
        }
        catch (JsonException)
        {
            error = "That file is not valid JSON.";
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = "Your customizations could not be imported: " + ex.Message;
            return false;
        }
    }

    private void ApplySnapshot(PersonalizationSnapshot look)
    {
        SetAccentOverrideHex(look.Accent);
        ApplyFont(look.BodyFont);
        _glowTier = NormalizeGlowTier(look.RingStrength);
        ApplyPersonalization(s =>
        {
            s.FontScale = look.FontScale;
            s.HeadingFontFamily = look.HeadingFont;
            s.CardElevation = look.CardElevation;
            s.SidebarStyle = look.SidebarStyle;
            s.FocusRingThickness = look.FocusRingThickness;
            s.GlowTier = _glowTier;
        });
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
