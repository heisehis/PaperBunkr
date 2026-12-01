using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class WhatsNewOverlayViewModel : ViewModelBase
{
    private readonly Action _requestClose;
    private readonly Action _openFullChangelog;

    public WhatsNewOverlayViewModel(Action requestClose, Action openFullChangelog)
    {
        _requestClose = requestClose;
        _openFullChangelog = openFullChangelog;
    }

    [ObservableProperty]
    private IReadOnlyList<ChangelogEntry> _entries = [];

    [ObservableProperty]
    private IReadOnlyList<ChangelogRow> _rows = [];

    [ObservableProperty]
    private bool _currentEntryOnly;

    [ObservableProperty]
    private string _headerText = string.Empty;

    public void Show(IReadOnlyList<ChangelogEntry> entries, bool currentEntryOnly)
    {
        Entries = entries;
        Rows = entries.Select((e, i) => ChangelogRow.For(e, isCurrent: false, startExpanded: currentEntryOnly || i == 0)).ToList();
        CurrentEntryOnly = currentEntryOnly;
        HeaderText = currentEntryOnly
            ? $"What's new in Paperbunkr {ReleaseVersion.DisplayString}"
            : $"Updated to Paperbunkr {ReleaseVersion.DisplayString}";
    }

    public static IReadOnlyList<ChangelogEntry> SelectEntriesSince(IReadOnlyList<ChangelogEntry> all, string? lastRunVersion)
    {
        if (string.IsNullOrWhiteSpace(lastRunVersion) || !Version.TryParse(lastRunVersion, out var since))
        {
            return [];
        }

        return ChangelogSelection.Visible(all)
            .Where(e => ReleaseVersion.TryParseHeading(e.Version, out var v) && ReleaseVersion.IsNewerThan(v, since))
            .ToList();
    }

    [RelayCommand]
    private void GotIt() => _requestClose();

    [RelayCommand]
    private void OpenFullChangelog()
    {
        _requestClose();
        _openFullChangelog();
    }
}
