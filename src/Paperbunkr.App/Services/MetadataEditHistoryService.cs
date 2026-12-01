using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists.Matching;

namespace Paperbunkr.App.Services;

public sealed class MetadataEditHistoryService
{
    public static readonly MetadataEditHistoryService Shared = new();

    private readonly Stack<MetadataEditHistoryEntry> _undoStack = new();
    private readonly Stack<MetadataEditHistoryEntry> _redoStack = new();

    public HealResult LastHealingResult { get; private set; } = HealResult.Nothing;

    public bool CanUndo => _undoStack.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    public static Dictionary<string, string?> CaptureSnapshot(Issue issue) =>
        BulkFieldRegistry.All.ToDictionary(f => f.Label, f => f.Get(issue));

    public void Record(string description, Dictionary<int, Dictionary<string, string?>> before, Dictionary<int, Dictionary<string, string?>> after)
    {
        _undoStack.Push(new MetadataEditHistoryEntry { Description = description, Before = before, After = after });
        _redoStack.Clear();
    }

    public void RecordBookEdit(string description, int bookId, Dictionary<string, string?> before, Dictionary<string, string?> after) =>
        RecordBookEdits(description, new() { [bookId] = before }, new() { [bookId] = after });

    public void RecordBookEdits(string description, Dictionary<int, Dictionary<string, string?>> before, Dictionary<int, Dictionary<string, string?>> after)
    {
        _undoStack.Push(new MetadataEditHistoryEntry
        {
            Description = description,
            Target = MetadataEditTarget.Book,
            Before = before,
            After = after,
        });
        _redoStack.Clear();
    }

    public string? Undo(System.Func<PaperbunkrDbContext> contextFactory)
    {
        if (_undoStack.Count == 0)
        {
            return null;
        }

        var entry = _undoStack.Pop();
        LastHealingResult = Apply(contextFactory, entry.Target, entry.Before);
        _redoStack.Push(entry);
        return entry.Description;
    }

    public string? Redo(System.Func<PaperbunkrDbContext> contextFactory)
    {
        if (_redoStack.Count == 0)
        {
            return null;
        }

        var entry = _redoStack.Pop();
        LastHealingResult = Apply(contextFactory, entry.Target, entry.After);
        _undoStack.Push(entry);
        return entry.Description;
    }

    private static HealResult Apply(System.Func<PaperbunkrDbContext> contextFactory, MetadataEditTarget target, Dictionary<int, Dictionary<string, string?>> snapshots)
    {
        using var context = contextFactory();

        if (target == MetadataEditTarget.Book)
        {
            var books = context.Books.Include(b => b.Tags).Where(b => snapshots.Keys.Contains(b.Id)).ToList();
            foreach (var book in books)
            {
                BookMetadataSnapshot.Apply(book, snapshots[book.Id]);
            }

            context.SaveChanges();
            return HealResult.Nothing;
        }

        var identityBefore = ReadingListHealingCoordinator.Capture(context, snapshots.Keys);
        var issues = context.Issues.Include(i => i.Series).Include(i => i.Tags)
            .Where(i => snapshots.Keys.Contains(i.Id)).ToList();
        foreach (var issue in issues)
        {
            var values = snapshots[issue.Id];
            foreach (var field in BulkFieldRegistry.All)
            {
                field.Set(issue, values.GetValueOrDefault(field.Label));
            }
        }

        context.SaveChanges();
        LibraryFolderScanner.SyncEntityIndexes(context, snapshots.Keys);
        var identityAfter = ReadingListHealingCoordinator.Capture(context, snapshots.Keys);
        var changed = ReadingListHealingCoordinator.Changed(identityBefore, identityAfter);
        return changed.Count == 0 ? HealResult.Nothing : ReadingListHealer.RecheckFor(context, changed);
    }
}
