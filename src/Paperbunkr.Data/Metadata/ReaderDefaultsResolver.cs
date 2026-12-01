using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ReaderDefaultsResolver
{
    public static ImageFitMode EffectiveFitMode(Issue? issue, Series? series, AppSettings settings) =>
        issue?.PageFitModeOverride ?? series?.PageFitModeOverride ?? settings.DefaultPageFitMode;

    public static bool EffectiveAutoRotate(Issue? issue, Series? series, AppSettings settings) =>
        issue?.AutoRotateOverride ?? series?.AutoRotateOverride ?? settings.DefaultAutoRotate;
}
