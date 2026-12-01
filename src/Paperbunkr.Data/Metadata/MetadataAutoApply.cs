using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class MetadataAutoApply
{
    public static bool ShouldApply(AppSettings settings, decimal confidence) =>
        settings.MetadataResolutionPolicy == MetadataResolutionPolicy.Automatic
        && confidence >= ClampThreshold(settings.AutoApplyMinConfidence);

    public static decimal ClampThreshold(decimal value) => Math.Clamp(value, 0m, 1m);
}
