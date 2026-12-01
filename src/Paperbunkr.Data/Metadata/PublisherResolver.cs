using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class PublisherResolver
{
    public static Publisher GetOrCreate(PaperbunkrDbContext context, string name)
    {
        string trimmed = name.Trim();
        var existing = context.Publishers.FirstOrDefault(p => p.Name.ToLower() == trimmed.ToLower());
        if (existing is not null)
        {
            return existing;
        }

        var publisher = new Publisher { Name = trimmed };
        context.Publishers.Add(publisher);
        context.SaveChanges();
        return publisher;
    }

    public static void SyncIssue(PaperbunkrDbContext context, int issueId)
    {
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null || string.IsNullOrWhiteSpace(issue.Publisher))
        {
            return;
        }

        var publisher = GetOrCreate(context, issue.Publisher);
        if (issue.PublisherEntityId != publisher.Id)
        {
            issue.PublisherEntityId = publisher.Id;
            context.SaveChanges();
        }
    }

    public static void SyncSeries(PaperbunkrDbContext context, int seriesId)
    {
        var series = context.Series.FirstOrDefault(s => s.Id == seriesId);
        if (series is null)
        {
            return;
        }

        string? name = context.Issues
            .Where(i => i.SeriesId == seriesId && i.Publisher != null && i.Publisher != "")
            .Select(i => i.Publisher)
            .FirstOrDefault() ?? series.Publisher;

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var publisher = GetOrCreate(context, name);
        if (series.PublisherEntityId != publisher.Id)
        {
            series.PublisherEntityId = publisher.Id;
            context.SaveChanges();
        }
    }
}
