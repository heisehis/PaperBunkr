using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Library;

namespace Paperbunkr.Mobile.Core.Tests.Library;

public class ReadingProgressTests
{
    [Fact]
    public void Moving_forward_raises_LastPageRead_and_going_back_never_lowers_it()
    {
        var p = ReadingProgress.Start.WithCurrentPage(5, 20);
        Assert.Equal(new ReadingProgress(5, 5), p);
        p = p.WithCurrentPage(2, 20);
        Assert.Equal(new ReadingProgress(2, 5), p);
        p = p.WithCurrentPage(4, 20);
        Assert.Equal(new ReadingProgress(4, 5), p);
        p = p.WithCurrentPage(9, 20);
        Assert.Equal(new ReadingProgress(9, 9), p);
    }

    [Fact]
    public void Pages_are_floored_at_zero_and_clamped_to_the_last_page()
    {
        Assert.Equal(new ReadingProgress(0, 0), ReadingProgress.Start.WithCurrentPage(-3, 20));
        Assert.Equal(new ReadingProgress(19, 19), ReadingProgress.Start.WithCurrentPage(50, 20));
        Assert.Equal(new ReadingProgress(50, 50), ReadingProgress.Start.WithCurrentPage(50, 0)); // unknown page count: no upper clamp
    }

    [Fact]
    public void ClampedTo_follows_CE_SetInfo()
    {
        Assert.Equal(new ReadingProgress(4, 9), new ReadingProgress(4, 30).ClampedTo(10));
        Assert.Equal(new ReadingProgress(9, 9), new ReadingProgress(25, 30).ClampedTo(10));
        Assert.Equal(new ReadingProgress(0, 0), new ReadingProgress(3, 7).ClampedTo(0));
        Assert.Equal(new ReadingProgress(3, 7), new ReadingProgress(3, 7).ClampedTo(10));
    }
}

public class DirectionResolverTests
{
    [Theory]
    [InlineData(MangaYesNo.YesAndRightToLeft, ReadingDirection.RightToLeft)]
    [InlineData(MangaYesNo.Yes, ReadingDirection.LeftToRight)]
    [InlineData(MangaYesNo.No, ReadingDirection.LeftToRight)]
    public void Each_known_Manga_value_maps_like_CE(MangaYesNo manga, ReadingDirection expected)
    {
        Assert.Equal(expected, DirectionResolver.FromMetadata(manga));
        // Metadata beats the last-used direction either way.
        Assert.Equal(expected, DirectionResolver.Resolve(null, manga, ReadingDirection.RightToLeft));
        Assert.Equal(expected, DirectionResolver.Resolve(null, manga, ReadingDirection.LeftToRight));
    }

    [Fact]
    public void Unknown_says_nothing_and_falls_back_to_last_used()
    {
        Assert.Null(DirectionResolver.FromMetadata(MangaYesNo.Unknown));
        Assert.Null(DirectionResolver.FromMetadata((MangaYesNo)42));
        Assert.Equal(ReadingDirection.RightToLeft, DirectionResolver.Resolve(null, MangaYesNo.Unknown, ReadingDirection.RightToLeft));
        Assert.Equal(ReadingDirection.LeftToRight, DirectionResolver.Resolve(null, MangaYesNo.Unknown, ReadingDirection.LeftToRight));
    }

    [Fact]
    public void Nothing_known_starts_left_to_right_like_CE()
    {
        Assert.Equal(ReadingDirection.LeftToRight, DirectionResolver.Resolve(null, MangaYesNo.Unknown, null));
    }

    [Fact]
    public void Override_beats_metadata_and_last_used()
    {
        Assert.Equal(ReadingDirection.LeftToRight, DirectionResolver.Resolve(ReadingDirection.LeftToRight, MangaYesNo.YesAndRightToLeft, ReadingDirection.RightToLeft));
        Assert.Equal(ReadingDirection.RightToLeft, DirectionResolver.Resolve(ReadingDirection.RightToLeft, MangaYesNo.No, ReadingDirection.LeftToRight));
    }
}
