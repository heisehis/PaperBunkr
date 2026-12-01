using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public static class ContentTypeFamily
{
    public static bool IsManga(ContentType contentType) =>
        contentType is ContentType.Manga or ContentType.Manhua or ContentType.Manhwa;
}
