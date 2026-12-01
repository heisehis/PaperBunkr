namespace Paperbunkr.Data.ComicVine;

public static class MetronLoginGuard
{
    public static readonly TimeSpan SameLoginPause = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(6);

    private static readonly object Gate = new();
    private static readonly List<(DateTime At, string Login)> Rejections = new();

    internal static Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

    public static bool ShouldHold(string login, out TimeSpan wait)
    {
        lock (Gate)
        {
            var now = Clock();
            Rejections.RemoveAll(r => now - r.At >= SameLoginPause);
            wait = TimeSpan.Zero;

            foreach (var rejection in Rejections.Where(r => r.Login == login))
            {
                wait = Max(wait, rejection.At + SameLoginPause - now);
            }

            var recent = Rejections.Where(r => now - r.At < Window).OrderBy(r => r.At).ToList();
            if (recent.Count >= 2)
            {
                wait = Max(wait, recent[^2].At + Window - now);
            }

            return wait > TimeSpan.Zero;
        }
    }

    public static void RecordRejected(string login)
    {
        lock (Gate)
        {
            Rejections.Add((Clock(), login));
        }
    }

    public static string HoldMessage(TimeSpan wait) =>
        $"Metron rejected this login a moment ago, so Paperbunkr is not sending it again for about {Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes))} minute(s). " +
        "Metron blocks an address for 24 hours after three failed logins in five minutes. Check the login under Preferences → Connections.";

    public static void Reset()
    {
        lock (Gate)
        {
            Rejections.Clear();
        }
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
