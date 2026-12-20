using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Organizing;

namespace Paperbunkr.App.Scraper;

public sealed partial class OrganizeResultDialogViewModel : ObservableObject
{
    private readonly Func<Task<UndoResult>> _undo;
    private readonly Action _close;

    public OrganizeResultDialogViewModel(IReadOnlyList<ProfileResult> results, Func<Task<UndoResult>> undo, Action close, string? notice = null)
    {
        _undo = undo;
        _close = close;
        Notice = notice;
        Done = results.Sum(r => r.Result.Succeeded.Count);
        InPlace = results.Sum(r => r.Result.AlreadyInPlace.Count);
        Skipped = results.Sum(r => r.Result.Skipped.Count);
        Failed = results.Sum(r => r.Result.Failed.Count);
        CanUndo = results.Any(r => r.Profile.Mode == OrganizerMode.Move && r.Result.Succeeded.Count > 0);
        bool copied = results.All(r => r.Profile.Mode == OrganizerMode.Copy);
        Headline = copied ? $"Copied {Done} comic{Plural(Done)}" : $"Organized {Done} comic{Plural(Done)}";
        FailureLines = results.SelectMany(r => r.Result.Failed).Take(8).Select(f => $"{f.Error}").ToList();
    }

    public int Done { get; }

    public int InPlace { get; }

    public int Skipped { get; }

    public int Failed { get; }

    public bool CanUndo { get; }

    public string Headline { get; }

    public IReadOnlyList<string> FailureLines { get; }

    public bool HasFailures => Failed > 0;

    public string? Notice { get; }

    public bool HasNotice => Notice is not null;

    [ObservableProperty]
    private string _undoStatus = string.Empty;

    [ObservableProperty]
    private bool _undone;

    public static string DescribeUndo(UndoResult result) =>
        result.Failed == 0
            ? $"Put {result.Reversed} comic{Plural(result.Reversed)} back."
            : $"Put {result.Reversed} comic{Plural(result.Reversed)} back; {result.Failed} could not be moved.";

    private static string Plural(int count) => count == 1 ? string.Empty : "s";

    [RelayCommand]
    private async Task UndoRun()
    {
        if (Undone)
        {
            return;
        }

        UndoStatus = DescribeUndo(await _undo());
        Undone = true;
    }

    [RelayCommand]
    private void Close() => _close();
}
