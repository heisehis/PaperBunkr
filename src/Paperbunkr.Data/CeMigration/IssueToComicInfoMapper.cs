using cYo.Projects.ComicRack.Engine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.CeMigration;

public static class IssueToComicInfoMapper
{
    public static void Apply(Issue issue, ComicInfo target)
    {
        if (issue.Series?.Name is { Length: > 0 } seriesName)
        {
            target.Series = seriesName;
        }

        target.Title = Str(issue.EffectiveTitle());
        target.Number = Str(issue.EffectiveNumber());
        target.Count = issue.EffectiveCount() ?? 0;
        target.Volume = int.TryParse(issue.EffectiveVolume(), out int volume) ? volume : 0;
        target.AlternateSeries = Str(issue.AlternateSeries);
        target.AlternateNumber = Str(issue.AlternateNumber);
        target.AlternateCount = issue.AlternateCount ?? 0;
        target.StoryArc = Str(issue.StoryArc);
        target.SeriesGroup = Str(issue.SeriesGroup);
        target.Summary = Str(issue.Summary);
        target.Notes = Str(issue.Notes);
        target.Review = Str(issue.Review);
        target.Year = issue.EffectiveYear() ?? 0;
        target.Month = issue.Month ?? 0;
        target.Day = issue.Day ?? 0;
        target.Writer = Str(issue.Writer);
        target.Penciller = Str(issue.Penciller);
        target.Inker = Str(issue.Inker);
        target.Colorist = Str(issue.Colorist);
        target.Letterer = Str(issue.Letterer);
        target.CoverArtist = Str(issue.CoverArtist);
        target.Editor = Str(issue.Editor);
        target.Translator = Str(issue.Translator);
        target.Publisher = Str(issue.Publisher);
        target.Imprint = Str(issue.Imprint);
        target.Genre = Str(issue.JoinedGenre());
        target.Tags = Str(issue.JoinedTags());
        target.Web = Str(issue.Web);
        target.LanguageISO = Str(issue.LanguageISO);
        target.Format = Str(issue.EffectiveFormat());
        target.AgeRating = Str(issue.AgeRating);
        target.Characters = Str(issue.Characters);
        target.Teams = Str(issue.Teams);
        target.Locations = Str(issue.Locations);
        target.MainCharacterOrTeam = Str(issue.MainCharacterOrTeam);
        target.ScanInformation = Str(issue.ScanInformation);

        target.CommunityRating = issue.CommunityRating ?? 0f;

        target.BlackAndWhite = issue.ColorMode switch
        {
            ColorMode.BlackAndWhite or ColorMode.Grayscale => YesNo.Yes,
            ColorMode.Color => YesNo.No,
            _ => YesNo.Unknown,
        };

        bool rightToLeft = issue.Series?.ReadingMode
            is ReadingMode.RightToLeft or ReadingMode.HorizontalContinuousRightToLeft;
        target.Manga = issue.Series?.ContentType switch
        {
            ContentType.Manga => rightToLeft ? MangaYesNo.YesAndRightToLeft : MangaYesNo.Yes,
            ContentType.Comic => MangaYesNo.No,
            _ => MangaYesNo.Unknown,
        };
    }

    private static string Str(string? value) => value ?? string.Empty;
}
