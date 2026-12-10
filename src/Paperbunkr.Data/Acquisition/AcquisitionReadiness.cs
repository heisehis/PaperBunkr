using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Acquisition;

public static class AcquisitionReadiness
{
    public static bool IsDownloadServiceConfigured(PaperbunkrDbContext context) =>
        !string.IsNullOrWhiteSpace(context.GetOrCreateAcquisitionSettings().ProwlarrUrl)
        && !string.IsNullOrWhiteSpace(CredentialStore.Get(context, "Prowlarr", CredentialKind.ApiKey));

    public static bool HasDownloadService(PaperbunkrDbContext context) =>
        context.GetOrCreateAcquisitionSettings().Enabled && IsDownloadServiceConfigured(context);

    public static ComicProvider? ReleaseSource(PaperbunkrDbContext context) =>
        ComicProviderFactory.IsAvailable(context, ComicProvider.Metron) ? ComicProvider.Metron
        : ComicProviderFactory.IsAvailable(context, ComicProvider.ComicVine) ? ComicProvider.ComicVine
        : null;

    public static bool HasReleaseSource(PaperbunkrDbContext context) => ReleaseSource(context) is not null;
}
