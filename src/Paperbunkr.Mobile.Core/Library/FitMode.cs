namespace Paperbunkr.Mobile.Core.Library;

/// <summary>
/// How the reader sizes a page: the subset of CE's <c>ImageFitMode</c> the phone offers (design §5). The numeric values are CE's
/// (<c>ComicRack.Engine/Display/ImageFitMode.cs</c>: Original = 0, Fit = 1, FitWidth = 2), so a stored value means the same thing
/// on both sides. CE's default is <see cref="FitWidth"/> (<c>ComicRack/Config/BookPageLayout.cs:76</c>).
/// </summary>
public enum FitMode
{
    /// <summary>CE <c>Original</c>: the page at its own pixel size.</summary>
    Original = 0,

    /// <summary>CE <c>Fit</c> ("Fit page"): the whole page visible.</summary>
    FitPage = 1,

    /// <summary>CE <c>FitWidth</c>: the page fills the width and scrolls vertically.</summary>
    FitWidth = 2,
}
