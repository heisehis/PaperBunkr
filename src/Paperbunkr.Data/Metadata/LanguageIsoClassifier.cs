using System;
using System.Globalization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class LanguageIsoClassifier
{
    public static bool TryClassify(string? languageIso, out ContentType contentType, out ReadingMode readingMode)
    {
        contentType = default;
        readingMode = default;

        if (string.IsNullOrWhiteSpace(languageIso))
        {
            return false;
        }

        string twoLetterCode;
        try
        {
            twoLetterCode = CultureInfo.GetCultureInfo(languageIso).TwoLetterISOLanguageName;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }

        switch (twoLetterCode)
        {
            case "ja":
                contentType = ContentType.Manga;
                readingMode = ReadingMode.RightToLeft;
                return true;
            case "ko":
                contentType = ContentType.Manhwa;
                readingMode = ReadingMode.Webtoon;
                return true;
            case "zh":
                contentType = ContentType.Manhua;
                readingMode = ReadingMode.Webtoon;
                return true;
            default:
                return false;
        }
    }
}
