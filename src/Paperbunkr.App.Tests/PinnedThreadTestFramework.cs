using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework("Paperbunkr.App.Tests.PinnedThreadTestFramework", "Paperbunkr.App.Tests")]

namespace Paperbunkr.App.Tests;

public static class PinnedThread
{
    private static readonly BlockingCollection<Action> Queue = new();

    private static readonly Thread Worker = StartWorker();

    private static Thread StartWorker()
    {
        var thread = new Thread(() =>
        {
            foreach (var work in Queue.GetConsumingEnumerable())
            {
                SynchronizationContext.SetSynchronizationContext(null);
                work();
                SynchronizationContext.SetSynchronizationContext(null);
            }
        }, maxStackSize: 16 * 1024 * 1024)
        {
            Name = "Paperbunkr.Tests.Pinned",
            IsBackground = true,
        };
        thread.Start();
        return thread;
    }

    public static bool IsCurrent => Thread.CurrentThread == Worker;

    public static T Run<T>(Func<T> work)
    {
        if (IsCurrent)
        {
            return work();
        }

        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Queue.Add(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception ex) { done.SetException(ex); }
        });
        return done.Task.GetAwaiter().GetResult();
    }
}

public sealed class PinnedThreadTestFramework : XunitTestFramework
{
    public PinnedThreadTestFramework(IMessageSink messageSink) : base(messageSink)
    {
    }

    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
        new PinnedExecutor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class PinnedExecutor : XunitTestFrameworkExecutor
    {
        public PinnedExecutor(AssemblyName assemblyName, ISourceInformationProvider sourceInformationProvider,
            IMessageSink diagnosticMessageSink)
            : base(assemblyName, sourceInformationProvider, diagnosticMessageSink)
        {
        }

        protected override async void RunTestCases(IEnumerable<IXunitTestCase> testCases,
            IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
        {
            var pinned = testCases.Select(tc => (IXunitTestCase)new PinnedTestCase(tc)).ToList();
            using var runner = new XunitTestAssemblyRunner(
                TestAssembly, pinned, DiagnosticMessageSink, executionMessageSink, executionOptions);
            await runner.RunAsync();
        }
    }

    private sealed class PinnedTestCase : LongLivedMarshalByRefObject, IXunitTestCase
    {
        private IXunitTestCase _inner = null!;

        public PinnedTestCase()
        {
        }

        public PinnedTestCase(IXunitTestCase inner) => _inner = inner;

        public string DisplayName => _inner.DisplayName;
        public string SkipReason => _inner.SkipReason;
        public ISourceInformation SourceInformation
        {
            get => _inner.SourceInformation;
            set => _inner.SourceInformation = value;
        }
        public ITestMethod TestMethod => _inner.TestMethod;
        public object[] TestMethodArguments => _inner.TestMethodArguments;
        public Dictionary<string, List<string>> Traits => _inner.Traits;
        public string UniqueID => _inner.UniqueID;
        public IMethodInfo Method => _inner.Method;
        public Exception InitializationException => _inner.InitializationException;
        public int Timeout => _inner.Timeout;

        public Task<RunSummary> RunAsync(IMessageSink diagnosticMessageSink, IMessageBus messageBus,
            object[] constructorArguments, ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource) =>
            PinnedThread.Run(() => _inner.RunAsync(
                diagnosticMessageSink, messageBus, constructorArguments, aggregator, cancellationTokenSource));

        public void Serialize(IXunitSerializationInfo info) => _inner.Serialize(info);

        public void Deserialize(IXunitSerializationInfo info) => _inner.Deserialize(info);
    }
}
