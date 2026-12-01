using System.Text;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Credentials;

public static class CredentialStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Paperbunkr.CredentialStore.v1");

    public static string? Get(PaperbunkrDbContext context, string provider, CredentialKind kind)
    {
        var row = context.ProviderCredentials
            .FirstOrDefault(c => c.Provider == provider && c.Kind == kind);
        if (row is null)
        {
            return null;
        }

        if (string.IsNullOrEmpty(row.Value))
        {
            return row.Value;
        }

        if (!IsEncrypted(row.Value))
        {
            var plain = row.Value;
            row.Value = Protect(plain);
            context.SaveChanges();
            return plain;
        }

        return TryUnprotect(row.Value);
    }

    public static bool IsEncrypted(string storedValue) => DpapiSecrets.IsProtected(storedValue);

    private static string Protect(string plain) => DpapiSecrets.Protect(plain, Entropy);

    private static string? TryUnprotect(string stored) => DpapiSecrets.TryUnprotect(stored, Entropy);

    public static void Set(PaperbunkrDbContext context, string provider, CredentialKind kind, string value)
    {
        var stored = string.IsNullOrEmpty(value) ? value : Protect(value);
        var existing = context.ProviderCredentials
            .FirstOrDefault(c => c.Provider == provider && c.Kind == kind);
        if (existing is null)
        {
            context.ProviderCredentials.Add(new ProviderCredential
            {
                Provider = provider,
                Kind = kind,
                Value = stored,
                UpdatedAt = DateTime.UtcNow,
            });
        }
        else
        {
            existing.Value = stored;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        context.SaveChanges();
    }

    public static void Delete(PaperbunkrDbContext context, string provider, CredentialKind kind)
    {
        var existing = context.ProviderCredentials
            .FirstOrDefault(c => c.Provider == provider && c.Kind == kind);
        if (existing is not null)
        {
            context.ProviderCredentials.Remove(existing);
            context.SaveChanges();
        }
    }

    public static bool HasCredentials(PaperbunkrDbContext context, string provider, params CredentialKind[] required)
    {
        var stored = context.ProviderCredentials
            .Where(c => c.Provider == provider)
            .ToList();

        return required.All(kind => stored.Any(c => c.Kind == kind && !string.IsNullOrEmpty(c.Value)));
    }
}
