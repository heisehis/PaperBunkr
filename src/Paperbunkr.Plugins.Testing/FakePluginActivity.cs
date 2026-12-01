using Paperbunkr.Plugins.Abstractions.Native;

namespace Paperbunkr.Plugins.Testing;

public sealed class FakePluginActivity : IPluginActivity
{
    public List<FakeJob> Jobs { get; } = new();

    public List<FakeAlert> Alerts { get; } = new();

    private readonly object _gate = new();

    public IPluginActivityHandle StartJob(string title, bool cancellable = true)
    {
        var job = new FakeJob(title, cancellable);
        lock (_gate)
        {
            Jobs.Add(job);
        }

        return job;
    }

    public void RaiseAlert(PluginAlertSeverity severity, string title, string? detail = null, string? dedupeKey = null)
    {
        lock (_gate)
        {
            Alerts.Add(new FakeAlert(severity, title, detail, dedupeKey));
        }
    }

    public sealed record FakeAlert(PluginAlertSeverity Severity, string Title, string? Detail, string? DedupeKey);

    public sealed class FakeJob : IPluginActivityHandle
    {
        public FakeJob(string title, bool cancellable)
        {
            Title = title;
            Cancellable = cancellable;
        }

        public string Title { get; }

        public bool Cancellable { get; }

        public List<string> Reports { get; } = new();

        public string? Outcome { get; private set; }

        public bool Disposed { get; private set; }

        public CancellationToken CancellationToken => default;

        public void Report(int done, int total, string? detail = null) => Reports.Add($"{done}/{total} {detail}".TrimEnd());

        public void Report(string detail) => Reports.Add(detail);

        public void Succeed(string summary) => Outcome = $"Succeeded: {summary}";

        public void Fail(string summary) => Outcome = $"Failed: {summary}";

        public void Dispose() => Disposed = true;
    }
}
