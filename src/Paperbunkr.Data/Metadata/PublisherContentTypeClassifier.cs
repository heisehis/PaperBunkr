using System;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class PublisherContentTypeClassifier
{
    private static readonly (string Key, ContentType ContentType, ReadingMode ReadingMode)[] Entries =
    {
        ("Marvel", ContentType.Comic, ReadingMode.LeftToRight),
        ("DC Comics", ContentType.Comic, ReadingMode.LeftToRight),
        ("Image Comics", ContentType.Comic, ReadingMode.LeftToRight),
        ("Boom! Studios", ContentType.Comic, ReadingMode.LeftToRight),
        ("IDW", ContentType.Comic, ReadingMode.LeftToRight),
        ("Valiant", ContentType.Comic, ReadingMode.LeftToRight),
        ("Dynamite", ContentType.Comic, ReadingMode.LeftToRight),
        ("Archie Comics", ContentType.Comic, ReadingMode.LeftToRight),
        ("Oni Press", ContentType.Comic, ReadingMode.LeftToRight),
        ("Vertigo", ContentType.Comic, ReadingMode.LeftToRight),
        ("WildStorm", ContentType.Comic, ReadingMode.LeftToRight),
        ("AfterShock", ContentType.Comic, ReadingMode.LeftToRight),
        ("Black Mask", ContentType.Comic, ReadingMode.LeftToRight),
        ("Top Cow", ContentType.Comic, ReadingMode.LeftToRight),

        ("Viz", ContentType.Manga, ReadingMode.RightToLeft),
        ("Shueisha", ContentType.Manga, ReadingMode.RightToLeft),
        ("Shogakukan", ContentType.Manga, ReadingMode.RightToLeft),
        ("Kodansha", ContentType.Manga, ReadingMode.RightToLeft),
        ("Square Enix", ContentType.Manga, ReadingMode.RightToLeft),
        ("Kadokawa", ContentType.Manga, ReadingMode.RightToLeft),
        ("Seven Seas", ContentType.Manga, ReadingMode.RightToLeft),
        ("Vertical Comics", ContentType.Manga, ReadingMode.RightToLeft),
        ("Yen Press", ContentType.Manga, ReadingMode.RightToLeft),
        ("Denpa", ContentType.Manga, ReadingMode.RightToLeft),
        ("One Peace Books", ContentType.Manga, ReadingMode.RightToLeft),

        ("WEBTOON", ContentType.Manhwa, ReadingMode.Webtoon),
        ("LINE Webtoon", ContentType.Manhwa, ReadingMode.Webtoon),
        ("Lezhin", ContentType.Manhwa, ReadingMode.Webtoon),
        ("Ize Press", ContentType.Manhwa, ReadingMode.Webtoon),
        ("D&C Media", ContentType.Manhwa, ReadingMode.Webtoon),
        ("Redice Studio", ContentType.Manhwa, ReadingMode.Webtoon),

        ("Kuaikan Manhua", ContentType.Manhua, ReadingMode.Webtoon),
        ("Bilibili Comics", ContentType.Manhua, ReadingMode.Webtoon),
    };

    public static bool TryClassify(string? publisher, out ContentType contentType, out ReadingMode readingMode)
    {
        contentType = default;
        readingMode = default;

        if (string.IsNullOrWhiteSpace(publisher))
        {
            return false;
        }

        foreach (var entry in Entries)
        {
            if (publisher.Contains(entry.Key, StringComparison.OrdinalIgnoreCase))
            {
                contentType = entry.ContentType;
                readingMode = entry.ReadingMode;
                return true;
            }
        }

        return false;
    }
}
