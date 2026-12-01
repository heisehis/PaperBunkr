using System.Security.Cryptography;
using System.Text;

namespace Paperbunkr.Sharing.Client;

public static class CredentialProtector
{
    public static bool IsProtectionAvailable => OperatingSystem.IsWindows();

    public static string Protect(string password)
    {
        if (!IsProtectionAvailable)
        {
            throw new PlatformNotSupportedException("No credential protection is available on this platform.");
        }

        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.CurrentUser));
    }

    public static string? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue) || !IsProtectionAvailable)
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedValue), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
