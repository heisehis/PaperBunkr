using System.Globalization;

namespace Paperbunkr.App.Services;

public static class CoverFingerprint
{
    public static string Stem(int id, string? filePath, long? fileSizeBytes) =>
        id.ToString(CultureInfo.InvariantCulture);

    public static bool TryGetId(string stem, out int id) =>
        int.TryParse(stem, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
}
