using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Platform;
using FluentIcons.Common;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed class MarkResolver
{
    public static MarkResolver Instance { get; } = new();

    private const string Root = "avares://Paperbunkr.App/Assets/Marks/";
    private const string PublisherIconsRoot = "avares://Paperbunkr.App/Assets/Icons/Publishers/";

    public const string ThemeTint = "$theme";

    private static readonly HashSet<string> MonochromeAssets = new(StringComparer.OrdinalIgnoreCase)
    {
        "anilist", "myanimelist", "kitsu", "mangaupdates",
        "prowlarr", "qbittorrent",
        "boom", "dynamite", "oni", "seven-seas", "dark-horse", "idw", "square-enix",
    };

    private static readonly Dictionary<string, string> ServiceInitials = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AniList"] = "AL", ["MyAnimeList"] = "MAL", ["MangaDex"] = "MD", ["MangaBaka"] = "MB",
        ["MangaUpdates"] = "MU", ["Kitsu"] = "KT", ["AnimePlanet"] = "AP", ["Anime-Planet"] = "AP",
        ["Shikimori"] = "SK", ["Bangumi"] = "BGM", ["GrandComicsDatabase"] = "GCD",
        ["Grand Comics Database"] = "GCD", ["LeagueOfComicGeeks"] = "LOCG",
        ["League of Comic Geeks"] = "LOCG", ["ComicVine"] = "CV", ["Metron"] = "MT",
        ["ComicBookReadingOrders"] = "CBRO", ["Comic Book Reading Orders"] = "CBRO",
        ["ComicArc"] = "ARC", ["ReadingOrders.net"] = "RON", ["ReadingOrdersNet"] = "RON",
        ["ReadThingsRight"] = "RTR", ["Prowlarr"] = "PR", ["qBittorrent"] = "QB",
    };

    private readonly AliasTable _publishers;
    private readonly AliasTable _mangaBakaPublishers;
    private readonly AliasTable _formats;
    private readonly AliasTable _ageRatings;
    private readonly Dictionary<string, string> _languageRegions;
    private readonly HashSet<string> _serviceAssets;
    private readonly HashSet<string> _publisherAssets;
    private readonly HashSet<string> _ageRatingAssets;
    private readonly HashSet<string> _formatAssets;
    private readonly HashSet<string> _flagAssets;
    private readonly PublisherIconIndex _publisherIcons;
    private readonly Dictionary<string, Uri> _publisherIconUris;

    private (PublisherIconIndex Index, Dictionary<string, string> Paths) _userIcons = (PublisherIconIndex.Build(Array.Empty<string>()), new());

    public static string UserIconsFolder => PublisherIconFolder.Path;

    public int UserIconCount => _userIcons.Paths.Count;

    public static string EnsureUserIconsFolder() => PublisherIconFolder.Ensure();

    public void ReloadUserIcons() => _userIcons = LoadUserIcons();

    private static (PublisherIconIndex, Dictionary<string, string>) LoadUserIcons()
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? mapIni = null;
        try
        {
            string dir = UserIconsFolder;
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    if (name.Equals("map.ini", StringComparison.OrdinalIgnoreCase))
                    {
                        mapIni = File.ReadAllText(file);
                    }
                    else
                    {
                        paths[name] = file;
                    }
                }
            }
        }
        catch (Exception)
        {
        }

        return (PublisherIconIndex.Build(paths.Keys, mapIni), paths);
    }

    private MarkSpec? UserRaster(string file) =>
        _userIcons.Paths.TryGetValue(file, out string? path) ? new MarkSpec(MarkKind.Raster, AssetPath: path) : null;

    public IReadOnlyList<string> AgeRatingCanonicals => _ageRatings.Canonicals;

    public MarkResolver()
    {
        _publishers = AliasTable.Load(Root + "publisher-aliases.tsv");
        _mangaBakaPublishers = AliasTable.Load(PublisherIconsRoot + "MangaBaka/mangabaka-aliases.tsv", NormalisePublisher);
        _formats = AliasTable.Load(Root + "format-aliases.tsv");
        _ageRatings = AliasTable.Load(Root + "age-rating-aliases.tsv", NormaliseRatingKey);
        _languageRegions = LoadLanguageRegions(Root + "language-regions.tsv");
        _serviceAssets = ListAssetStems(Root + "Services");
        _publisherAssets = ListAssetStems(Root + "Publishers");
        _ageRatingAssets = ListAssetStems(Root + "AgeRatings");
        _formatAssets = ListAssetStems(Root + "Formats");
        _flagAssets = ListAssetStems(Root + "Flags");
        (_publisherIcons, _publisherIconUris) = LoadPublisherIcons();
        _userIcons = LoadUserIcons();
    }

    private static string NormaliseRatingKey(string s) =>
        new(s.Trim().ToLowerInvariant().Where(c => c is not (' ' or '-' or '+' or '_')).ToArray());

    public MarkSpec ResolveService(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return MarkSpec.None;
        }

        string stem = ServiceStem(id);
        if (_serviceAssets.Contains(stem))
        {
            return Svg("Services", stem);
        }

        string initials = ServiceInitials.TryGetValue(id.Trim(), out var i) ? i : Initials(id);
        return new MarkSpec(MarkKind.LetterMark, Text: initials);
    }

    private static string ServiceStem(string id) => id.Trim().ToLowerInvariant() switch
    {
        "anime-planet" or "animeplanet" => "animeplanet",
        "myanimelist" or "mal" => "myanimelist",
        "grandcomicsdatabase" or "grand comics database" => "gcd",
        "leagueofcomicgeeks" or "league of comic geeks" => "locg",
        "comicbookreadingorders" or "comic book reading orders" => "cbro",
        "readingorders.net" or "readingordersnet" => "readingorders",
        "readthingsright" => "readthingsright",
        var s => new string(s.Where(c => char.IsLetterOrDigit(c)).ToArray()),
    };

    public MarkSpec ResolvePublisher(string? publisher, int? year = null, int? month = null)
    {
        if (string.IsNullOrWhiteSpace(publisher))
        {
            return MarkSpec.None;
        }

        string normalised = NormalisePublisher(publisher);
        bool inTable = _publishers.TryResolve(normalised, out AliasRow row);

        var names = new List<string> { publisher.Trim(), normalised };
        if (inTable && !names.Contains(row.Canonical, StringComparer.OrdinalIgnoreCase))
        {
            names.Add(row.Canonical);
            names.Add(NormalisePublisher(row.Canonical));
        }

        var user = _userIcons;
        if (user.Paths.Count > 0)
        {
            if (year is int uy && user.Index.FindEra(names, uy, month) is { } userEra && UserRaster(userEra) is { } userEraSpec)
            {
                return userEraSpec;
            }

            if ((user.Index.FindUndated(names) ?? user.Index.FindNewestEra(names)) is { } userFile && UserRaster(userFile) is { } userSpec)
            {
                return userSpec;
            }
        }

        if (year is int y && _publisherIcons.FindEra(names, y, month) is { } eraFile && Raster(eraFile) is { } era)
        {
            return era;
        }

        if (inTable)
        {
            string? asset = string.IsNullOrWhiteSpace(row.Col3) ? null : row.Col3;
            if (asset is not null && _publisherAssets.Contains(asset))
            {
                return Svg("Publishers", asset);
            }
        }

        string? file = _publisherIcons.FindUndated(names) ?? _publisherIcons.FindNewestEra(names);
        if (file is not null && Raster(file) is { } raster)
        {
            return raster;
        }

        if (_mangaBakaPublishers.TryResolve(normalised, out AliasRow mangaBaka) &&
            !string.IsNullOrWhiteSpace(mangaBaka.Col3))
        {
            string path = PublisherIconsRoot + "MangaBaka/" + Uri.EscapeDataString(mangaBaka.Col3);
            if (Path.GetExtension(mangaBaka.Col3).Equals(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return new MarkSpec(MarkKind.SvgAsset, AssetPath: path);
            }

            return new MarkSpec(MarkKind.Raster, AssetPath: path);
        }

        if (inTable)
        {
            return new MarkSpec(MarkKind.LetterMark, Text: Initials(row.Canonical),
                Background: string.IsNullOrWhiteSpace(row.Col4) ? null : row.Col4);
        }

        return MarkSpec.PlainText(publisher);
    }

    private MarkSpec? Raster(string file) =>
        _publisherIconUris.TryGetValue(file, out Uri? uri)
            ? new MarkSpec(MarkKind.Raster, AssetPath: uri.ToString())
            : null;

    private static (PublisherIconIndex, Dictionary<string, Uri>) LoadPublisherIcons()
    {
        var uris = new Dictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);
        string? mapIni = null;
        try
        {
            foreach (Uri uri in AssetLoader.GetAssets(new Uri(PublisherIconsRoot), null))
            {
                string name = Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
                if (name.Equals("map.ini", StringComparison.OrdinalIgnoreCase))
                {
                    using Stream stream = AssetLoader.Open(uri);
                    using var reader = new StreamReader(stream);
                    mapIni = reader.ReadToEnd();
                }
                else
                {
                    uris[name] = uri;
                }
            }
        }
        catch (Exception)
        {
        }

        return (PublisherIconIndex.Build(uris.Keys, mapIni), uris);
    }

    internal static string NormalisePublisher(string value)
    {
        string v = value.Trim().ToLowerInvariant();
        foreach (string suffix in new[] { " comics", " publishing", " entertainment", " press", " inc", " ltd", " llc", " books", " co" })
        {
            if (v.EndsWith(suffix, StringComparison.Ordinal))
            {
                v = v[..^suffix.Length].TrimEnd();
            }
        }

        return v;
    }

    public MarkSpec ResolveFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return MarkSpec.None;
        }

        if (_formats.TryResolve(format.Trim().ToLowerInvariant(), out AliasRow row))
        {
            string stem = !string.IsNullOrWhiteSpace(row.Col6)
                ? row.Col6
                : new string(row.Canonical.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            if (_formatAssets.Contains(stem))
            {
                return new MarkSpec(MarkKind.SvgAsset, AssetPath: Root + "Formats/" + stem + ".svg");
            }
        }

        return ResolveLabelled(_formats, format);
    }

    public MarkSpec ResolveAgeRating(string? ageRating)
    {
        if (string.IsNullOrWhiteSpace(ageRating))
        {
            return MarkSpec.None;
        }

        if (!_ageRatings.TryResolve(NormaliseRatingKey(ageRating), out AliasRow row))
        {
            return MarkSpec.PlainText(ageRating);
        }

        if (!string.IsNullOrWhiteSpace(row.Col3) && _ageRatingAssets.Contains(row.Col3))
        {
            return new MarkSpec(MarkKind.SvgAsset, AssetPath: Root + "AgeRatings/" + row.Col3 + ".svg");
        }

        if (row.Col6.StartsWith("au:", StringComparison.OrdinalIgnoreCase))
        {
            return new MarkSpec(MarkKind.Raster, AssetPath: Root + "AgeRatingsAustralia/" + row.Col6[3..] + ".png");
        }

        string label = string.IsNullOrWhiteSpace(row.Col4) ? row.Canonical.ToUpperInvariant() : row.Col4;
        string? bg = string.IsNullOrWhiteSpace(row.Col5) ? null : row.Col5;
        return new MarkSpec(MarkKind.LetterMark, Text: label, Background: bg);
    }

    private static MarkSpec ResolveLabelled(AliasTable table, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return MarkSpec.None;
        }

        if (!table.TryResolve(value.Trim().ToLowerInvariant(), out AliasRow row))
        {
            return MarkSpec.PlainText(value);
        }

        string label = string.IsNullOrWhiteSpace(row.Col4) ? row.Canonical.ToUpperInvariant() : row.Col4;
        string? bg = string.IsNullOrWhiteSpace(row.Col5) ? null : row.Col5;

        if (!string.IsNullOrWhiteSpace(row.Col3) && Enum.TryParse<Symbol>(row.Col3, out var symbol))
        {
            return new MarkSpec(MarkKind.Glyph, Glyph: symbol, Text: label, Background: bg);
        }

        return new MarkSpec(MarkKind.LetterMark, Text: label, Background: bg);
    }

    public MarkSpec ResolveLanguage(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso))
        {
            return MarkSpec.None;
        }

        string key = iso.Trim().ToLowerInvariant().Replace('_', '-');
        if (!_languageRegions.TryGetValue(key, out var region) && key.Contains('-'))
        {
            _languageRegions.TryGetValue(key[..key.IndexOf('-')], out region);
        }

        if (!string.IsNullOrEmpty(region) && _flagAssets.Contains(region))
        {
            return new MarkSpec(MarkKind.Flag, AssetPath: Root + "Flags/" + region + ".svg");
        }

        return new MarkSpec(MarkKind.Text, Text: iso.Trim().ToUpperInvariant());
    }

    public IReadOnlyList<MarkSpec> ResolveSpecial(Issue? issue)
    {
        if (issue is null)
        {
            return Array.Empty<MarkSpec>();
        }

        var marks = new List<MarkSpec>();

        ContentType content = issue.Series?.ContentType ?? ContentType.Unknown;
        if (content is ContentType.Manga or ContentType.Manhwa or ContentType.Manhua)
        {
            marks.Add(new MarkSpec(MarkKind.Glyph, Glyph: Symbol.Book, Text: content.ToString().ToUpperInvariant()));
        }

        if (issue.ColorMode is ColorMode.BlackAndWhite or ColorMode.Grayscale)
        {
            marks.Add(new MarkSpec(MarkKind.LetterMark, Text: "B/W"));
        }

        return marks;
    }

    public MarkSpec ResolveReadingStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Enum.TryParse<ReadingStatus>(value.Trim(), ignoreCase: true, out var status))
        {
            return MarkSpec.None;
        }

        var p = ReadingStatusPresentation.For(status);
        return p.HasGlyph ? new MarkSpec(MarkKind.Glyph, Glyph: p.Glyph, Text: p.Label, Foreground: p.Hex) : MarkSpec.None;
    }

    public MarkSpec ResolveScanGroup(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? MarkSpec.None
            : new MarkSpec(MarkKind.Glyph, Glyph: Symbol.PeopleTeam, Text: value.Trim());

    private static MarkSpec Svg(string folder, string stem) => new(
        MarkKind.SvgAsset,
        AssetPath: Root + folder + "/" + stem + ".svg",
        Foreground: MonochromeAssets.Contains(stem) ? ThemeTint : null);

    internal static string Initials(string name)
    {
        var words = name.Split(new[] { ' ', '-', '&', '.', '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return "?";
        }

        if (words.Length == 1)
        {
            return words[0].Length <= 4 && words[0].ToUpperInvariant() == words[0]
                ? words[0]
                : char.ToUpperInvariant(words[0][0]).ToString();
        }

        return string.Concat(words.Take(3).Select(w => char.ToUpperInvariant(w[0])));
    }

    private static HashSet<string> ListAssetStems(string folderAvares)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (Uri uri in AssetLoader.GetAssets(new Uri(folderAvares + "/"), null))
            {
                string path = uri.AbsolutePath;
                if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    set.Add(Path.GetFileNameWithoutExtension(path));
                }
            }
        }
        catch (Exception)
        {
        }

        return set;
    }

    private static Dictionary<string, string> LoadLanguageRegions(string avares)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string a, string b) in ReadTsv(avares, 2))
        {
            map[a] = b;
        }

        return map;
    }

    private static IEnumerable<(string, string)> ReadTsv(string avares, int minCols)
    {
        using Stream stream = AssetLoader.Open(new Uri(avares));
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] parts = line.Split('\t');
            if (parts.Length >= minCols)
            {
                yield return (parts[0].Trim(), parts[1].Trim());
            }
        }
    }

    internal readonly record struct AliasRow(string Canonical, string Col3, string Col4, string Col5, string Col6);

    internal sealed class AliasTable
    {
        private readonly Dictionary<string, AliasRow> _byKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _canonicals = new();

        public IReadOnlyList<string> Canonicals => _canonicals;

        public static AliasTable Load(string avares, Func<string, string>? normaliseKey = null)
        {
            normaliseKey ??= s => s.Trim().ToLowerInvariant();
            var table = new AliasTable();
            using Stream stream = AssetLoader.Open(new Uri(avares));
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] p = line.Split('\t');
                if (p.Length < 2)
                {
                    continue;
                }

                string canonical = p[0].Trim();
                if (canonical.Length > 0)
                {
                    table._canonicals.Add(canonical);
                }

                var row = new AliasRow(
                    canonical,
                    p.Length > 2 ? p[2].Trim() : string.Empty,
                    p.Length > 3 ? p[3].Trim() : string.Empty,
                    p.Length > 4 ? p[4].Trim() : string.Empty,
                    p.Length > 5 ? p[5].Trim() : string.Empty);

                table._byKey[normaliseKey(canonical)] = row;
                foreach (string alias in p[1].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    table._byKey[normaliseKey(alias)] = row;
                }
            }

            return table;
        }

        public bool TryResolve(string normalisedKey, out AliasRow row) => _byKey.TryGetValue(normalisedKey, out row);
    }
}
