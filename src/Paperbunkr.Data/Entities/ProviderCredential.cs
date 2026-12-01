namespace Paperbunkr.Data.Entities;

public class ProviderCredential
{
    public int Id { get; set; }

    public string Provider { get; set; } = string.Empty;

    public CredentialKind Kind { get; set; }

    public string Value { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }
}
