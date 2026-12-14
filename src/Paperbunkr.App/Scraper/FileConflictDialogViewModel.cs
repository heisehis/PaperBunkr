using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.Organizing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed record ConflictFacts(string Label, long? SizeBytes, int? Pages, DateTime? Modified, string? Format)
{
    public string SizeText => SizeBytes is { } b ? FormatSize(b) : "size unknown";

    public string PagesText => Pages is { } p ? $"{p} pages" : "pages unknown";

    public string ModifiedText => Modified is { } m ? m.ToString("d MMM yyyy") : "date unknown";

    public string FormatText => string.IsNullOrWhiteSpace(Format) ? "format unknown" : Format!.TrimStart('.').ToUpperInvariant();

    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.0} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0} KB",
        _ => $"{bytes} B",
    };
}

public sealed partial class FileConflictDialogViewModel : ObservableObject
{
    public ConflictFacts? Incoming { get; init; }

    public ConflictFacts? Existing { get; init; }

    public bool HasFacts => Incoming is not null && Existing is not null;

    public string Hint => BuildHint(Incoming, Existing);

    public static string BuildHint(ConflictFacts? incoming, ConflictFacts? existing)
    {
        if (incoming is null || existing is null)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        if (incoming.Pages is { } ip && existing.Pages is { } ep && ip != ep)
        {
            parts.Add(ip > ep ? "The incoming file has more pages." : "The file already there has more pages.");
        }

        if (incoming.SizeBytes is { } isz && existing.SizeBytes is { } esz && isz != esz)
        {
            parts.Add(isz > esz ? "The incoming file is larger." : "The file already there is larger.");
        }

        if (parts.Count == 0)
        {
            parts.Add(incoming.Pages is null && existing.Pages is null && incoming.SizeBytes == existing.SizeBytes
                ? "Nothing here tells the two files apart."
                : "The two files look the same size.");
        }

        return string.Join(" ", parts);
    }

    private readonly Action<(CollisionResolution Resolution, bool ApplyToAllRemaining)> _resolve;

    public string IncomingBookLabel { get; }
    public string ExistingBookLabel { get; }
    public string DestinationPath { get; }

    [ObservableProperty]
    private bool _applyToAllRemaining;

    public FileConflictDialogViewModel(string incomingBookLabel, string existingBookLabel, string destinationPath,
        Action<(CollisionResolution Resolution, bool ApplyToAllRemaining)> resolve)
    {
        IncomingBookLabel = incomingBookLabel;
        ExistingBookLabel = existingBookLabel;
        DestinationPath = destinationPath;
        _resolve = resolve;
    }

    [RelayCommand]
    private void Replace() => _resolve((CollisionResolution.Replace, ApplyToAllRemaining));

    [RelayCommand]
    private void Rename() => _resolve((CollisionResolution.Rename, ApplyToAllRemaining));

    [RelayCommand]
    private void Skip() => _resolve((CollisionResolution.Skip, ApplyToAllRemaining));
}
