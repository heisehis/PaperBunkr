using System;
using System.Text.RegularExpressions;

namespace Paperbunkr.Data.Metadata;

public static class TitleNormalizer
{
    private static readonly Regex RxVolume = new(@"\bv(ol(ume)?)?\.?\s?\d+\b\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxSpecial = new(@"[^a-z0-9]|\bthe\b|\band\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool NamesMatch(string a, string b, bool ignoreVolume = true)
    {
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (ignoreVolume)
        {
            string av = RxVolume.Replace(a, string.Empty).Trim();
            string bv = RxVolume.Replace(b, string.Empty).Trim();
            if (string.Equals(av, bv, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return string.Equals(StripDown(a), StripDown(b), StringComparison.OrdinalIgnoreCase);
    }

    public static string StripDown(string s) => RxSpecial.Replace(s, string.Empty);

    public static string StripVolume(string s) => RxVolume.Replace(s, string.Empty).Trim();
}
