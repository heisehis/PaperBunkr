using System;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public sealed record PageReportUndo(int IssueId, int PageNumber, bool WasNew, PageReportReason PreviousReason, bool PreviousAcknowledged);

public static class PageReportService
{
    public static PageReportUndo Upsert(PaperbunkrDbContext context, int issueId, int pageNumber, PageReportReason reason)
    {
        var existing = context.PageReports.FirstOrDefault(r => r.IssueId == issueId && r.PageNumber == pageNumber);
        if (existing is null)
        {
            context.PageReports.Add(new PageReport
            {
                IssueId = issueId,
                PageNumber = pageNumber,
                Reason = reason,
                CreatedAt = DateTime.UtcNow,
            });
            context.SaveChanges();
            return new PageReportUndo(issueId, pageNumber, WasNew: true, reason, PreviousAcknowledged: false);
        }

        var undo = new PageReportUndo(issueId, pageNumber, WasNew: false, existing.Reason, existing.Acknowledged);
        existing.Reason = reason;
        existing.Acknowledged = false;
        context.SaveChanges();
        return undo;
    }

    public static void Undo(PaperbunkrDbContext context, PageReportUndo undo)
    {
        var report = context.PageReports.FirstOrDefault(r => r.IssueId == undo.IssueId && r.PageNumber == undo.PageNumber);
        if (report is null)
        {
            return;
        }

        if (undo.WasNew)
        {
            context.PageReports.Remove(report);
        }
        else
        {
            report.Reason = undo.PreviousReason;
            report.Acknowledged = undo.PreviousAcknowledged;
        }

        context.SaveChanges();
    }

    public static void Acknowledge(PaperbunkrDbContext context, int reportId)
    {
        var report = context.PageReports.Find(reportId);
        if (report is null)
        {
            return;
        }

        report.Acknowledged = true;
        context.SaveChanges();
    }

    public static void Remove(PaperbunkrDbContext context, int reportId)
    {
        var report = context.PageReports.Find(reportId);
        if (report is null)
        {
            return;
        }

        context.PageReports.Remove(report);
        context.SaveChanges();
    }
}
