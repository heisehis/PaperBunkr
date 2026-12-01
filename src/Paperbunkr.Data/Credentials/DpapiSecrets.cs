using System.Security.Cryptography;
using System.Text;

namespace Paperbunkr.Data.Credentials;

public static class DpapiSecrets
{
    public const string Prefix = "dpapi1:";

    public static bool IsSupported => OperatingSystem.IsWindows();

    public static bool IsProtected(string stored) => stored.StartsWith(Prefix, StringComparison.Ordinal);

    public static string Protect(string plain, byte[] entropy)
    {
        var cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), entropy, DataProtectionScope.CurrentUser);
        return Prefix + Convert.ToBase64String(cipher);
    }

    public static string? TryUnprotect(string stored, byte[] entropy)
    {
        if (!IsProtected(stored))
        {
            return null;
        }

        try
        {
            var cipher = Convert.FromBase64String(stored[Prefix.Length..]);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(cipher, entropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or PlatformNotSupportedException)
        {
            return null;
        }
    }
}
