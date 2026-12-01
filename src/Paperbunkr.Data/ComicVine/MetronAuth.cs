using System.Net.Http.Headers;
using System.Text;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.ComicVine;

public sealed record MetronAuth(string Scheme, string Parameter)
{
    public const string Provider = "Metron";

    public const string TokenScheme = "Token";

    public const string BearerScheme = "Bearer";

    public bool IsToken => Scheme != "Basic";

    public string Key => $"{Scheme} {Parameter}";

    public AuthenticationHeaderValue Header() => new(Scheme, Parameter);

    public static MetronAuth Basic(string username, string password) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}")));

    public static MetronAuth Token(string token, string? scheme = null) =>
        new(NormalizeScheme(scheme), token.Trim());

    public MetronAuth WithOtherScheme() => this with { Scheme = Scheme == BearerScheme ? TokenScheme : BearerScheme };

    public static string NormalizeScheme(string? scheme) =>
        string.Equals(scheme?.Trim(), TokenScheme, StringComparison.OrdinalIgnoreCase) ? TokenScheme : BearerScheme;

    public static MetronAuth? Load(PaperbunkrDbContext context)
    {
        var token = CredentialStore.Get(context, Provider, CredentialKind.ApiToken);
        if (!string.IsNullOrWhiteSpace(token))
        {
            return Token(token, CredentialStore.Get(context, Provider, CredentialKind.AuthScheme));
        }

        var user = CredentialStore.Get(context, Provider, CredentialKind.Username);
        var password = CredentialStore.Get(context, Provider, CredentialKind.Password);
        return string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password) ? null : Basic(user, password);
    }

    public static bool IsConfigured(PaperbunkrDbContext context) =>
        CredentialStore.HasCredentials(context, Provider, CredentialKind.ApiToken)
        || CredentialStore.HasCredentials(context, Provider, CredentialKind.Username, CredentialKind.Password);

    public static bool HasToken(PaperbunkrDbContext context) => CredentialStore.HasCredentials(context, Provider, CredentialKind.ApiToken);

    public static bool HasLegacyLogin(PaperbunkrDbContext context) =>
        CredentialStore.HasCredentials(context, Provider, CredentialKind.Username, CredentialKind.Password);
}
