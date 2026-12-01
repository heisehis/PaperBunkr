using System.Globalization;
using System.Net.Http.Headers;

namespace Paperbunkr.Data.ComicVine;

public static class MetronQuota
{
    public const double ReserveFraction = 0.10;

    public const int MinimumReserve = 50;

    private static readonly object Gate = new();
    private static int? _limit;
    private static int? _remaining;
    private static DateTimeOffset _reset;

    internal static Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    public static void Observe(HttpResponseHeaders headers)
    {
        if (!TryGetLong(headers, "X-RateLimit-Sustained-Remaining", out long remaining) || !TryGetLong(headers, "X-RateLimit-Sustained-Reset", out long reset))
        {
            return;
        }

        lock (Gate)
        {
            _remaining = (int)Math.Clamp(remaining, 0, int.MaxValue);
            _reset = DateTimeOffset.FromUnixTimeSeconds(reset);
            if (TryGetLong(headers, "X-RateLimit-Sustained-Limit", out long limit))
            {
                _limit = (int)Math.Clamp(limit, 0, int.MaxValue);
            }
        }
    }

    public static bool BackgroundShouldWait(out TimeSpan untilReset)
    {
        lock (Gate)
        {
            untilReset = TimeSpan.Zero;
            var now = Clock();
            if (_remaining is not int remaining || _reset <= now)
            {
                return false;
            }

            int reserve = Math.Max(MinimumReserve, (int)Math.Ceiling((_limit ?? 5000) * ReserveFraction));
            if (remaining > reserve)
            {
                return false;
            }

            untilReset = _reset - now;
            return true;
        }
    }

    public static void Reset()
    {
        lock (Gate)
        {
            _limit = null;
            _remaining = null;
            _reset = default;
        }
    }

    private static bool TryGetLong(HttpResponseHeaders headers, string name, out long value)
    {
        value = 0;
        return headers.TryGetValues(name, out var values)
            && long.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
