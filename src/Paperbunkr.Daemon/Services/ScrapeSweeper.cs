using Microsoft.EntityFrameworkCore;
using Paperbunkr.Daemon.Events;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Daemon.Services;

public sealed class ScrapeSweeper(
    Func<PaperbunkrDbContext> createContext,
    ScrapeByIdService scraper,
    IEventPublisher events,
    Action<int>? onScraped = null,
    Func<DateTime>? now = null)
{
    public const int MaxAttempts = 5;
    public const int BatchSize = 5;

    private readonly Func<DateTime> _now = now ?? (() => DateTime.UtcNow);

    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(5.0 * attempts * attempts);

    public bool HasWork()
    {
        using var context = createContext();
        return context.GetOrCreateAcquisitionSettings().ScrapeOnImport && Eligible(context).Any();
    }

    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        List<int> ids;
        using (var context = createContext())
        {
            if (!context.GetOrCreateAcquisitionSettings().ScrapeOnImport)
            {
                return 0;
            }

            ids = Eligible(context).OrderBy(w => w.ImportedAt).Select(w => w.Id).Take(BatchSize).ToList();
        }

        foreach (int id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ScrapeOneAsync(id, cancellationToken).ConfigureAwait(false);
        }

        return ids.Count;
    }

    private IQueryable<WantedIssue> Eligible(PaperbunkrDbContext context)
    {
        var now = _now();
        return context.WantedIssues.Where(w =>
            w.IssueId != null
            && (w.ScrapeStatus == ScrapeStatus.Pending
                || (w.ScrapeStatus == ScrapeStatus.Failed
                    && !w.ScrapeFailureIsTerminal
                    && w.ScrapeAttempts < MaxAttempts
                    && w.ScrapeLastAttemptAt != null
                    && w.ScrapeLastAttemptAt <= now.AddMinutes(-5.0 * w.ScrapeAttempts * w.ScrapeAttempts))));
    }

    private async Task ScrapeOneAsync(int wantedId, CancellationToken cancellationToken)
    {
        var outcome = await scraper.ScrapeAsync(wantedId, cancellationToken).ConfigureAwait(false);

        string label;
        bool willRetry = false;
        using (var context = createContext())
        {
            var wanted = context.WantedIssues.Include(w => w.WatchedSeries).FirstOrDefault(w => w.Id == wantedId);
            if (wanted is null)
            {
                return;
            }

            label = $"{wanted.WatchedSeries?.Name} #{wanted.IssueNumber}";
            wanted.ScrapeAttempts++;
            wanted.ScrapeLastAttemptAt = _now();

            if (outcome.Kind == ScrapeResultKind.Scraped)
            {
                wanted.ScrapeStatus = ScrapeStatus.Scraped;
                wanted.ScrapeError = null;
                wanted.ScrapeFailureIsTerminal = false;
            }
            else
            {
                wanted.ScrapeStatus = ScrapeStatus.Failed;
                wanted.ScrapeError = outcome.Message;
                wanted.ScrapeFailureIsTerminal = outcome.Kind == ScrapeResultKind.Terminal;
                willRetry = outcome.Kind == ScrapeResultKind.Retryable && wanted.ScrapeAttempts < MaxAttempts;
            }

            context.SaveChanges();
        }

        if (outcome.Kind == ScrapeResultKind.Scraped)
        {
            if (outcome.IssueId is int issueId && outcome.Changed.Count > 0)
            {
                onScraped?.Invoke(issueId);
            }

            events.Publish(new IssueScrapedEvent(wantedId, label, outcome.Changed.Count));
        }
        else
        {
            events.Publish(new IssueScrapeFailedEvent(wantedId, label, outcome.Message ?? "Couldn't add details.", willRetry));
        }
    }

    public static bool Requeue(PaperbunkrDbContext context, int wantedId)
    {
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Id == wantedId && w.ScrapeStatus == ScrapeStatus.Failed);
        if (wanted is null)
        {
            return false;
        }

        wanted.ScrapeStatus = ScrapeStatus.Pending;
        wanted.ScrapeAttempts = 0;
        wanted.ScrapeFailureIsTerminal = false;
        wanted.ScrapeError = null;
        context.SaveChanges();
        return true;
    }

    public static bool Dismiss(PaperbunkrDbContext context, int wantedId)
    {
        var wanted = context.WantedIssues.FirstOrDefault(w => w.Id == wantedId && w.ScrapeStatus == ScrapeStatus.Failed);
        if (wanted is null)
        {
            return false;
        }

        wanted.ScrapeStatus = ScrapeStatus.NotApplicable;
        context.SaveChanges();
        return true;
    }
}
