namespace Paperbunkr.Data.ComicVine;

public static class ComicVineImagePacer
{
    public static readonly TimeSpan Spacing = TimeSpan.FromMilliseconds(1100);

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _last = DateTimeOffset.MinValue;

    internal static Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = (t, ct) => Task.Delay(t, ct);

    public static bool IsComicVineImage(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.EndsWith("comicvine.gamespot.com", StringComparison.OrdinalIgnoreCase);

    public static async Task<T> RunAsync<T>(Func<Task<T>> download, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (ComicVineHttp.Handler.PausedUntil is { } pausedUntil && pausedUntil > DateTimeOffset.UtcNow)
            {
                await Delay(pausedUntil - DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false);
            }

            var wait = _last + Spacing - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                await Delay(wait, cancellationToken).ConfigureAwait(false);
            }

            try
            {
                return await download().ConfigureAwait(false);
            }
            finally
            {
                _last = DateTimeOffset.UtcNow;
            }
        }
        finally
        {
            Gate.Release();
        }
    }
}
