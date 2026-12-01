using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Paperbunkr.App.Services;

public class ThumbnailHandlerService
{
    public const string ThumbnailProviderKey = "{e357fccd-a995-4576-b01f-234630154e96}";

    public const string HandlerClsid = "{7fd4d2e6-ec36-4ed3-88b8-9360ce98535b}";

    public const string HandlerDllName = "Paperbunkr.ShellThumbnails.dll";

    private const string PaperbunkrProgIdPrefix = "Paperbunkr.";

    internal const string NothingBefore = "<none>";

    public static readonly IReadOnlyList<string> AllThumbnailExtensions = new[]
    {
        ".cbz", ".cbr", ".cb7", ".cbt", ".pdf", ".djvu", ".epub", ".mobi", ".azw", ".azw3",
    };

    private readonly IThumbnailRegistry _registry;
    private readonly string _appDirectory;

    public ThumbnailHandlerService()
        : this(new WindowsThumbnailRegistry(), AppContext.BaseDirectory)
    {
    }

    internal ThumbnailHandlerService(IThumbnailRegistry registry, string appDirectory)
    {
        _registry = registry;
        _appDirectory = appDirectory;
    }

    public string HandlerDllPath => Path.Combine(_appDirectory, HandlerDllName);

    public bool IsHandlerInstalled => File.Exists(HandlerDllPath);

    public IReadOnlyList<string> SupportedExtensions =>
        File.Exists(Path.Combine(_appDirectory, "Resources", "ddjvu.exe"))
            ? AllThumbnailExtensions
            : AllThumbnailExtensions.Where(e => e != ".djvu").ToList();

    public bool IsSupported(string extension) => SupportedExtensions.Contains(Normalize(extension), StringComparer.OrdinalIgnoreCase);

    public bool IsEnabled(string extension) =>
        string.Equals(_registry.GetEffectiveHandlerClsid(Normalize(extension)), HandlerClsid, StringComparison.OrdinalIgnoreCase);

    public string? GetOtherOwner(string extension)
    {
        string? clsid = _registry.GetEffectiveHandlerClsid(Normalize(extension));
        if (clsid is null || string.Equals(clsid, HandlerClsid, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return _registry.DescribeHandler(clsid) ?? "another program";
    }

    public void SetEnabled(IEnumerable<string> extensions, bool enabled)
    {
        var requested = extensions.Select(Normalize).Where(IsSupported).Distinct().ToList();
        if (requested.Count == 0)
        {
            return;
        }

        if (enabled && !IsHandlerInstalled)
        {
            throw new FileNotFoundException("Paperbunkr's thumbnail handler isn't installed with this build.", HandlerDllPath);
        }

        foreach (string ext in requested)
        {
            if (enabled)
            {
                Enable(ext);
            }
            else
            {
                Disable(ext);
            }
        }

        RemoveClassIfUnused();
        _registry.RefreshShell();
    }

    public IReadOnlyList<string> UnownedExtensions() =>
        SupportedExtensions.Where(ext => IsEnabled(ext) || GetOtherOwner(ext) is null).ToList();

    public void DisableAll()
    {
        foreach (string ext in _registry.SavedExtensions().ToList())
        {
            Disable(ext);
        }

        RemoveClassIfUnused();
        _registry.RefreshShell();
    }

    public void ReapplyAfterAssociationChange()
    {
        foreach (string ext in _registry.SavedExtensions().ToList())
        {
            Enable(ext);
        }

        _registry.RefreshShell();
    }

    private void Enable(string ext)
    {
        EnsureClassRegistered();
        var saved = _registry.GetSaved(ext);

        foreach (var location in saved.Keys.Where(l => !IsExtensionLocation(ext, l) && !_registry.ClassesKeyExists(ParentProgId(l))).ToList())
        {
            _registry.DeleteSavedLocation(ext, location);
        }

        saved = _registry.GetSaved(ext);

        foreach (string location in LocationsFor(ext))
        {
            if (!saved.ContainsKey(location))
            {
                _registry.SetSaved(ext, location, _registry.GetClassesValue(location) ?? NothingBefore);
            }

            _registry.SetClassesValue(location, null, HandlerClsid);
        }
    }

    private void Disable(string ext)
    {
        foreach (var (location, previous) in _registry.GetSaved(ext))
        {
            bool isExtensionKey = IsExtensionLocation(ext, location);
            if (previous == NothingBefore)
            {
                _registry.DeleteClassesKeyTree(location);
            }
            else if (isExtensionKey || _registry.ClassesKeyExists(ParentProgId(location)))
            {
                _registry.SetClassesValue(location, null, previous);
            }
        }

        _registry.DeleteSaved(ext);
    }

    private IEnumerable<string> LocationsFor(string ext)
    {
        yield return ext + @"\ShellEx\" + ThumbnailProviderKey;

        string? progId = _registry.GetClassesValue(ext);
        if (progId is not null && progId.StartsWith(PaperbunkrProgIdPrefix, StringComparison.Ordinal))
        {
            yield return progId + @"\ShellEx\" + ThumbnailProviderKey;
        }
    }

    private static bool IsExtensionLocation(string ext, string location) =>
        location.StartsWith(ext + @"\", StringComparison.OrdinalIgnoreCase);

    private static string ParentProgId(string location) => location[..location.IndexOf('\\')];

    private void EnsureClassRegistered()
    {
        string classKey = @"CLSID\" + HandlerClsid;
        _registry.SetClassesValue(classKey, null, "Paperbunkr cover thumbnails");
        _registry.SetClassesValue(classKey + @"\InprocServer32", null, HandlerDllPath);
        _registry.SetClassesValue(classKey + @"\InprocServer32", "ThreadingModel", "Apartment");
    }

    private void RemoveClassIfUnused()
    {
        if (_registry.SavedExtensions().Count == 0)
        {
            _registry.DeleteClassesKeyTree(@"CLSID\" + HandlerClsid);
        }
    }

    private static string Normalize(string extension) =>
        (extension.StartsWith('.') ? extension : "." + extension).ToLowerInvariant();
}
