using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrMetadataWriter : IMetadataWriter
{
    public Func<Paperbunkr.App.Services.ConfirmDialogRequest, System.Threading.Tasks.Task<int>>? ShowDialog { get; init; }

    public Func<Paperbunkr.Data.PaperbunkrDbContext> CreateContext { get; init; } = PaperbunkrDb.CreateContext;

    public IMetadataWriteBatch BeginBatch() =>
        new PaperbunkrMetadataWriteBatch(CreateContext(), ShowDialog ?? (_ => System.Threading.Tasks.Task.FromResult(-1)));

    public bool SetFormat(Issue issue, string? value) =>
        Write(issue.Id, "Format", q => q, i => i.Format = value);

    public bool SetBookAge(Issue issue, string? value) =>
        Write(issue.Id, "BookAge", q => q, i => i.BookAge = value);

    public bool SetCustomValue(Issue issue, string name, string? value) =>
        Write(issue.Id, $"CustomValue '{name}'", q => q.Include(i => i.CustomValues), i =>
        {
            var existing = i.CustomValues.FirstOrDefault(cv => cv.Name == name);
            if (value is null)
            {
                if (existing is not null)
                {
                    i.CustomValues.Remove(existing);
                }
            }
            else if (existing is null)
            {
                i.CustomValues.Add(new IssueCustomValue { IssueId = i.Id, Name = name, Value = value });
            }
            else
            {
                existing.Value = value;
            }
        });

    public bool AddTag(Issue issue, string tag) =>
        Write(issue.Id, $"add tag '{tag}'", q => q.Include(i => i.Tags), i =>
        {
            var values = i.Tags.Where(t => t.Field == IssueTagField.Tags).Select(t => t.Value).Append(tag);
            i.MergeFrom(IssueTagField.Tags, values);
        });

    public bool RemoveTag(Issue issue, string tag) =>
        Write(issue.Id, $"remove tag '{tag}'", q => q.Include(i => i.Tags), i =>
        {
            var values = i.Tags.Where(t => t.Field == IssueTagField.Tags)
                .Select(t => t.Value)
                .Where(v => !string.Equals(v, tag, StringComparison.OrdinalIgnoreCase));
            i.MergeFrom(IssueTagField.Tags, values);
        });

    private static bool Write(int issueId, string field, Func<IQueryable<Issue>, IQueryable<Issue>> include, Action<Issue> apply)
    {
        if (PluginInvocationContext.Current is { WritesAllowed: false })
        {
            return false;
        }

        using var context = PaperbunkrDb.CreateContext();
        var tracked = include(context.Issues).FirstOrDefault(i => i.Id == issueId);
        if (tracked is null)
        {
            return false;
        }

        apply(tracked);
        context.SaveChanges();

        string pluginKey = PluginInvocationContext.Current?.PluginKey ?? "(unknown)";
        DiagnosticsService.LogMilestone($"Plugin '{pluginKey}' set {field} on Issue #{issueId}");
        return true;
    }
}
