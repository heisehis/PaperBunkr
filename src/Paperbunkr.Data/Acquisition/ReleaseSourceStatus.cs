namespace Paperbunkr.Data.Acquisition;

public static class ReleaseSourceStatus
{
    public static Action<string>? Log { get; set; }

    public static string? VerseDb { get; private set; }

    public static void Report(string? status)
    {
        VerseDb = status;
        if (status is not null)
        {
            Log?.Invoke(status);
        }
    }
}
