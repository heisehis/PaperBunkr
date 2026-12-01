using System.Collections.Concurrent;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.Plugins;

public enum DomainHookProblemKind
{
    Failed,

    TimedOut,

    EventsDropped,
}

public sealed record DomainHookProblem(Command Command, string Hook, DomainHookProblemKind Kind, string Message);

public sealed class DomainHookDispatcher
{
    public const int DefaultQueueCapacity = 16;

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private readonly PluginEngine _engine;
    private readonly Action<DomainHookProblem> _onProblem;
    private readonly TimeSpan _timeout;
    private readonly int _capacity;
    private readonly ConcurrentDictionary<Command, Lane> _lanes = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<(Command, DomainHookProblemKind)> _reported = new();
    private readonly object _reportedGate = new();

    public DomainHookDispatcher(PluginEngine engine, Action<DomainHookProblem> onProblem, TimeSpan? timeout = null, int queueCapacity = DefaultQueueCapacity)
    {
        _engine = engine;
        _onProblem = onProblem;
        _timeout = timeout ?? DefaultTimeout;
        _capacity = queueCapacity;
    }

    public void Dispatch<TGlobals>(string hook, Func<IPluginEnvironment, TGlobals> globalsFactory)
        where TGlobals : PluginGlobals
    {
        foreach (Command command in _engine.GetCommands(hook).ToList())
        {
            IPluginEnvironment? environment = command.Environment;
            if (environment is null)
            {
                continue;
            }

            Lane lane = _lanes.GetOrAdd(command, c => new Lane(this, c));
            lane.Enqueue(hook, token =>
            {
                TGlobals globals = globalsFactory(environment);
                globals.CancellationToken = token;
                return command.InvokeAsync(globals);
            });
        }
    }

    public bool IsIdle => _lanes.Values.All(l => l.IsIdle);

    public async Task<bool> WaitForIdleAsync(TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (!IsIdle)
        {
            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            await Task.Delay(10).ConfigureAwait(false);
        }

        return true;
    }

    public bool IsHung(Command command) => _lanes.TryGetValue(command, out Lane? lane) && lane.Hung;

    public int QueuedCount(Command command) => _lanes.TryGetValue(command, out Lane? lane) ? lane.QueuedCount : 0;

    private void Report(Command command, string hook, DomainHookProblemKind kind, string message)
    {
        lock (_reportedGate)
        {
            if (!_reported.Add((command, kind)))
            {
                return;
            }
        }

        try
        {
            _onProblem(new DomainHookProblem(command, hook, kind, message));
        }
        catch (Exception)
        {
        }
    }

    private sealed record Work(string Hook, Func<CancellationToken, Task<object?>> Run);

    private sealed class Lane
    {
        private readonly DomainHookDispatcher _owner;
        private readonly Command _command;
        private readonly object _gate = new();
        private readonly Queue<Work> _queue = new();
        private bool _running;

        public Lane(DomainHookDispatcher owner, Command command)
        {
            _owner = owner;
            _command = command;
        }

        public bool Hung { get; private set; }

        public bool IsIdle
        {
            get
            {
                lock (_gate)
                {
                    return !_running && _queue.Count == 0;
                }
            }
        }

        public int QueuedCount
        {
            get
            {
                lock (_gate)
                {
                    return _queue.Count;
                }
            }
        }

        public void Enqueue(string hook, Func<CancellationToken, Task<object?>> run)
        {
            bool dropped = false;
            bool start = false;
            lock (_gate)
            {
                if (_queue.Count >= _owner._capacity)
                {
                    _queue.Dequeue();
                    dropped = true;
                }

                _queue.Enqueue(new Work(hook, run));
                if (!_running)
                {
                    _running = true;
                    start = true;
                }
            }

            if (dropped)
            {
                _command.Stats.RecordDropped();
                _owner.Report(_command, hook, DomainHookProblemKind.EventsDropped,
                    $"\"{_command.Name}\" ({hook}) can't keep up - its queue of {_owner._capacity} waiting events is full, so the oldest is being dropped.");
            }

            if (start)
            {
                _ = Task.Run(LoopAsync);
            }
        }

        private async Task LoopAsync()
        {
            while (true)
            {
                Work work;
                lock (_gate)
                {
                    if (!_queue.TryDequeue(out work!))
                    {
                        _running = false;
                        return;
                    }
                }

                await RunOneAsync(work).ConfigureAwait(false);
            }
        }

        private async Task RunOneAsync(Work work)
        {
            using var cancellation = new CancellationTokenSource();
            Task<object?> invocation;
            try
            {
                invocation = Task.Run(() => work.Run(cancellation.Token));
            }
            catch (Exception ex)
            {
                _owner.Report(_command, work.Hook, DomainHookProblemKind.Failed, FailureMessage(work.Hook, ex));
                return;
            }

            bool timedOut = false;
            using (var delayCancellation = new CancellationTokenSource())
            {
                Task finished = await Task.WhenAny(invocation, Task.Delay(_owner._timeout, delayCancellation.Token)).ConfigureAwait(false);
                delayCancellation.Cancel();
                if (finished != invocation)
                {
                    timedOut = true;
                    cancellation.Cancel();
                    Hung = true;
                    _command.Stats.RecordTimeout();
                    _owner.Report(_command, work.Hook, DomainHookProblemKind.TimedOut,
                        $"\"{_command.Name}\" ({work.Hook}) is still running after {_owner._timeout.TotalSeconds:0.#}s and was asked to stop. It won't be given new events until it finishes.");
                }
            }

            try
            {
                await invocation.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timedOut)
            {
            }
            catch (Exception ex)
            {
                _owner.Report(_command, work.Hook, DomainHookProblemKind.Failed, FailureMessage(work.Hook, ex));
            }
            finally
            {
                Hung = false;
            }
        }

        private string FailureMessage(string hook, Exception ex) => $"\"{_command.Name}\" ({hook}) failed: {ex.Message}";
    }
}
