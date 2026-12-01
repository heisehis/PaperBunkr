using cYo.Common.Drawing;
using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.CeMigration;

public static class IssuePageToComicInfoMapper
{
    public static void Apply(IEnumerable<IssuePage> pages, ComicInfo target)
    {
        foreach (var page in pages.Where(p => p.PageNumber >= 0).OrderBy(p => p.PageNumber))
        {
            int index = target.Pages.FindIndex(p => p.ImageIndex == page.PageNumber);
            if (index < 0)
            {
                if (page.PageNumber < target.Pages.Count)
                {
                    continue;
                }

                target.GetPage(page.PageNumber, add: true);
                index = page.PageNumber;
            }

            var current = target.Pages[index];
            target.UpdatePageType(index, MapPageType(page.PageType, current.PageType));
            target.UpdatePageRotation(index, MapRotation(page.RotationDegrees));
            target.UpdatePagePosition(index, MapSpreadPosition(page.SpreadPosition));
        }
    }

    public static ComicPageType MapPageType(PageType type, ComicPageType current) => type switch
    {
        PageType.Cover => ComicPageType.FrontCover,
        PageType.Advertisement => ComicPageType.Advertisement,
        PageType.Deleted => ComicPageType.Deleted,
        _ => current is ComicPageType.FrontCover or ComicPageType.Advertisement or ComicPageType.Deleted ? ComicPageType.Story : current,
    };

    public static ImageRotation MapRotation(int degrees) => (((degrees % 360) + 360) % 360) switch
    {
        90 => ImageRotation.Rotate90,
        180 => ImageRotation.Rotate180,
        270 => ImageRotation.Rotate270,
        _ => ImageRotation.None,
    };

    public static ComicPagePosition MapSpreadPosition(PageSpreadPosition? position) => position switch
    {
        PageSpreadPosition.Near => ComicPagePosition.Near,
        PageSpreadPosition.Far => ComicPagePosition.Far,
        _ => ComicPagePosition.Default,
    };
}
