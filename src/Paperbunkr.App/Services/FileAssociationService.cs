using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

internal sealed record BookAssociationFormat(string Name, string[] Extensions);

public class FileAssociationService
{
    private const string TypeIdPrefix = "Paperbunkr.";

    public static readonly IReadOnlyList<string> ComicAssociationExtensions = new[]
    {
        ".pdf", ".cbz", ".cbr", ".cb7", ".cbt", ".cbw", ".djvu",
    };

    private static readonly IReadOnlyList<BookAssociationFormat> BookFormats = new[]
    {
        new BookAssociationFormat("EPUB", new[] { ".epub" }),
        new BookAssociationFormat("FB2", new[] { ".fb2", ".zip" }),
        new BookAssociationFormat("Kindle / MOBI", new[] { ".mobi", ".azw", ".azw3" }),
    };

    public static readonly IReadOnlyList<string> BookAssociationExtensions =
        BookFormats.SelectMany(f => f.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private readonly IShellFileAssociation _shell;

    public FileAssociationService()
        : this(new WindowsShellFileAssociation())
    {
    }

    internal FileAssociationService(IShellFileAssociation shell)
    {
        _shell = shell;
    }

    public IReadOnlyList<FileAssociationSummary> GetAvailableFormats()
    {
        var comicRows = Providers.Readers.GetSourceFormats()
            .GroupBy(f => f.Name)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => ToSummary(g.Key, g.SelectMany(f => f.Extensions).Distinct().ToList()));

        var bookRows = BookFormats
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(f => ToSummary(f.Name, f.Extensions));

        return comicRows.Concat(bookRows).ToList();
    }

    private FileAssociationSummary ToSummary(string formatName, IReadOnlyList<string> extensions)
    {
        string typeId = TypeIdFor(formatName);
        bool associated = extensions.Count > 0 && extensions.All(ext => _shell.IsRegistered(typeId, ext));
        return new FileAssociationSummary
        {
            Name = formatName,
            ExtensionList = string.Join(", ", extensions),
            IsAssociated = associated,
            Extensions = extensions,
        };
    }

    public void SetComicAssociationsFor(IEnumerable<string> extensions, bool associated)
    {
        var requested = extensions
            .Select(NormalizeExtension)
            .Where(ext => ComicAssociationExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (requested.Count == 0)
        {
            return;
        }

        var formatNames = Providers.Readers.GetSourceFormats()
            .Where(f => f.Extensions.Any(ext => requested.Contains(ext)))
            .Select(f => f.Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (string formatName in formatNames)
        {
            SetAssociated(formatName, associated);
        }
    }

    public void SetBookAssociationsFor(IEnumerable<string> extensions, bool associated)
    {
        var requested = extensions
            .Select(NormalizeExtension)
            .Where(ext => BookAssociationExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (requested.Count == 0)
        {
            return;
        }

        var formatNames = BookFormats
            .Where(f => f.Extensions.Any(ext => requested.Contains(ext)))
            .Select(f => f.Name)
            .ToList();

        foreach (string formatName in formatNames)
        {
            SetAssociated(formatName, associated);
        }
    }

    private static string NormalizeExtension(string ext)
    {
        ext = ext.Trim();
        return ext.StartsWith('.') ? ext : "." + ext;
    }

    public void SetAssociated(string formatName, bool associated)
    {
        var comicFormat = Providers.Readers.GetSourceFormats().FirstOrDefault(f => f.Name == formatName);
        IEnumerable<string>? extensions = comicFormat?.Extensions
            ?? BookFormats.FirstOrDefault(f => f.Name == formatName)?.Extensions;
        if (extensions is null)
        {
            return;
        }

        string typeId = TypeIdFor(formatName);
        string appPath = Environment.ProcessPath ?? string.Empty;

        foreach (string ext in extensions)
        {
            if (associated)
            {
                _shell.Register(typeId, ext, formatName, appPath);
            }
            else
            {
                _shell.Unregister(typeId, ext);
            }
        }

        _shell.RefreshShell();
    }

    private static string TypeIdFor(string formatName) => TypeIdPrefix + Regex.Replace(formatName, @"\W", string.Empty);
}
