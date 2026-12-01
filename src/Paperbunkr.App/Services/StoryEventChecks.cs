using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.Services;

public static class StoryEventChecks
{
    public sealed record EventOrderInputs(ICbroTimeline? Cbro, IMetronEventLists? Metron, IMetronUniverses? Universes = null)
    {
        public static EventOrderInputs None { get; } = new(null, null);

        public static EventOrderInputs Live()
        {
            using var context = PaperbunkrDb.CreateContext();
            var metron = ComicProviderFactory.Create(context, ComicProvider.Metron, ComicVineRequestPriority.Low);
            return new EventOrderInputs(new ComicBookReadingOrdersSource(), metron as IMetronEventLists, metron as IMetronUniverses);
        }
    }

    public sealed record Result(StoryEventIdentitySweepSummary Identity, EventOrderSummary Order, EventConnectorSummary Connector, int UniversesUpdated = 0)
    {
        public string Text => Identity.Merges.Count > 0
            ? $"{Identity.Text} · {Order.Text} · {Connector.Text}\n{Identity.MergeDetails}"
            : $"{Identity.Text} · {Order.Text} · {Connector.Text}";
    }

    public static async Task<string> RunAsync(IProgress<(int Done, int Total)>? progress, CancellationToken cancellationToken) =>
        (await RunDetailedAsync(null, null, progress, cancellationToken).ConfigureAwait(false)).Text;

    public static async Task<Result> RunDetailedAsync(
        IReadOnlyDictionary<ComicProvider, IArcIdentitySource>? sources,
        EventOrderInputs? orderInputs,
        IProgress<(int Done, int Total)>? progress,
        CancellationToken cancellationToken)
    {
        if (sources is null)
        {
            using var context = PaperbunkrDb.CreateContext();
            sources = ProviderArcIdentitySource.CreateAvailable(context);
        }

        var identity = await StoryEventIdentitySweep.RunAsync(
            () => PaperbunkrDb.CreateContext(), sources, null, StoryEventIdentitySweep.DefaultBatchSize, progress, cancellationToken).ConfigureAwait(false);

        orderInputs ??= EventOrderInputs.Live();
        var order = await EventOrderSweep.RunAsync(
            () => PaperbunkrDb.CreateContext(), orderInputs.Cbro, orderInputs.Metron, EventOrderSweep.DefaultMetronBatchSize, DateTime.UtcNow, cancellationToken).ConfigureAwait(false);

        using var gcd = Paperbunkr.Data.Gcd.GcdDataStore.TryOpen();
        var connector = await EventConnectorSweep.RunAsync(() => PaperbunkrDb.CreateContext(), cancellationToken, gcd).ConfigureAwait(false);

        int universes = orderInputs.Universes is null
            ? 0
            : await ContinuityUniverseSweep.RunAsync(() => PaperbunkrDb.CreateContext(), orderInputs.Universes, ContinuityUniverseSweep.DefaultBatchSize, cancellationToken).ConfigureAwait(false);
        return new Result(identity, order, connector, universes);
    }
}
