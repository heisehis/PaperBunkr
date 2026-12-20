using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Store;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class ReaderScreenViewModel
{
    public ReaderInfoPanelViewModel Info { get; } = new();

    public event Action<int>? OpenDetailsRequested;

    public event Action<int>? EditPropertiesRequested;
    public event Action<ComicMetadataEntityKind, string>? OpenEntityRequested;

    [RelayCommand]
    private void ToggleInfoPanel()
    {
        if (!HasInfo)
        {
            return;
        }

        if (Info.Model is null)
        {
            return;
        }

        Info.IsOpen = !Info.IsOpen;
    }

    [RelayCommand]
    private void OpenInfoDetails()
    {
        if (!HasInfo)
        {
            return;
        }

        if (_loadedSeriesId is int seriesId)
        {
            Info.Close();
            OpenDetailsRequested?.Invoke(seriesId);
        }
    }

    [RelayCommand]
    private void EditInfoProperties()
    {
        if (!HasInfo)
        {
            return;
        }

        if (_loadedIssueId is int issueId)
        {
            Info.Close();
            EditPropertiesRequested?.Invoke(issueId);
        }
    }

    private void RefreshInfoPanel(IReaderBookSession session)
    {
        if (!HasInfo)
        {
            return;
        }

        var issue = session.Issue;
        var context0 = session.ResolveContext(_activeReadingListId, _activeStoryEventId, _activeQueue);
        var genres = session.Tags(IssueTagField.Genre).ToList();
        var tags = session.Tags(IssueTagField.Tags).ToList();
        Info.IsOpen = false;
        Info.OpenEntity = (kind, name) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            Info.Close();
            OpenEntityRequested?.Invoke(kind, name);
        });
        Info.Set(ReaderInfoBuilder.Build(issue, session.Series.Name, context0, genres, tags), session.Settings.InfoPanelShowSummary);
    }
}
