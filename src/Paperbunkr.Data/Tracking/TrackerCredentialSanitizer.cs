using System;

namespace Paperbunkr.Data.Tracking;

public static class TrackerCredentialSanitizer
{
    private const string BearerPrefix = "Bearer ";

    public static string SanitizeToken(string pasted) => StripBearerPrefix(pasted.Trim());

    public static string SanitizeFragmentToken(string pasted)
    {
        string trimmed = pasted.Trim();
        const string marker = "access_token=";
        int index = trimmed.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            string afterMarker = trimmed[(index + marker.Length)..];
            int ampersand = afterMarker.IndexOf('&');
            trimmed = (ampersand >= 0 ? afterMarker[..ampersand] : afterMarker).Trim();
        }

        return StripBearerPrefix(trimmed);
    }

    private static string StripBearerPrefix(string value) =>
        value.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase) ? value[BearerPrefix.Length..].Trim() : value;
}
