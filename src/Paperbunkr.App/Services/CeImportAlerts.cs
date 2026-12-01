using System;
using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Services;

public static class CeImportAlerts
{
    private const int MaxLines = 8;

    public static ActivityAlert? Build(IReadOnlyList<string>? notes, string what)
    {
        if (notes is null || notes.Count == 0)
        {
            return null;
        }

        string detail = string.Join(Environment.NewLine, notes.Take(MaxLines));
        if (notes.Count > MaxLines)
        {
            detail += $"{Environment.NewLine}…and {notes.Count - MaxLines} more.";
        }

        return new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Warning,
            Title = $"{(string.IsNullOrWhiteSpace(what) ? "ComicRack import" : $"ComicRack {what} import")}: {notes.Count} thing{(notes.Count == 1 ? "" : "s")} to check",
            Detail = detail,
        };
    }

    public static void RaiseIfAny(IActivityService? activity, IReadOnlyList<string>? notes, string what)
    {
        if (activity is not null && Build(notes, what) is { } alert)
        {
            activity.RaiseAlert(alert);
        }
    }
}
