namespace Paperbunkr.Data.Entities;

public class RemoteSource
{
    public int Id { get; set; }

    public string InstanceId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 7614;

    public string CertFingerprint { get; set; } = string.Empty;

    public string? ProtectedPassword { get; set; }

    public string? LastCatalogEtag { get; set; }

    public DateTime? LastSyncedAt { get; set; }

    public bool IsOffline { get; set; }

    public bool HostChanged { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
