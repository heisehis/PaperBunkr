using cYo.Projects.ComicRack.Engine;
using cYo.Projects.ComicRack.Engine.IO.Provider;

namespace Paperbunkr.Data.Metadata;

public static class EmbeddedComicInfoReader
{
    public static ComicInfo? TryRead(string filePath)
    {
        try
        {
            using var provider = Providers.Readers.CreateSourceProvider(filePath);
            if (provider is not IInfoStorage infoStorage)
            {
                return null;
            }

            provider.Open(async: false);
            return infoStorage.LoadInfo(InfoLoadingMethod.Complete);
        }
        catch
        {
            return null;
        }
    }
}
