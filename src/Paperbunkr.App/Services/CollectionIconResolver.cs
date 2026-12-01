using System;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public static class CollectionIconResolver
{
    public static CollectionIcon? Resolve(string? stored, string? folder = null)
    {
        var icon = CollectionIcon.Parse(stored);
        return icon is not null && CanDraw(icon, folder) ? icon : null;
    }

    public static bool CanDraw(CollectionIcon icon, string? folder = null) => icon.Kind switch
    {
        CollectionIconKind.Publisher => HasPublisherLogo(icon.Key),
        CollectionIconKind.File => System.IO.File.Exists(System.IO.Path.Combine(folder ?? CollectionIconFolder.Path, icon.Key)),
        _ => true,
    };

    public static bool HasPublisherLogo(string? publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher))
        {
            return false;
        }

        try
        {
            return MarkResolver.Instance.ResolvePublisher(publisher).Kind is MarkKind.SvgAsset or MarkKind.Raster;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
