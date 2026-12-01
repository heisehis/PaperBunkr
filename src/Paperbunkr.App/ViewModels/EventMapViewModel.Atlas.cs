using System.Collections.Generic;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services.EventMap;

namespace Paperbunkr.App.ViewModels;

public sealed record AtlasUndatedEvent(int EventId, string Name);

public sealed partial class EventMapViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUndatedEvents), nameof(UndatedLabel), nameof(UndatedEvents))]
    private ContinuityAtlas _atlas = ContinuityAtlas.Empty;

    public bool IsAtlasMode => MapMode == EventMapMode.Atlas;

    public bool IsAtlasAvailable => IsContinuityScope;

    public bool HasUndatedEvents => Atlas.Undated.Count > 0;

    public string UndatedLabel => $"Undated · {Atlas.Undated.Count}";

    public IReadOnlyList<AtlasUndatedEvent> UndatedEvents => Atlas.Undated.Select(u => new AtlasUndatedEvent(u.EventId, u.Name)).ToArray();

    public event System.Action? FitAtlasRequested;

    [RelayCommand]
    private void ShowAtlasMode() => SetMapMode(EventMapMode.Atlas);

    [RelayCommand]
    private void FitAtlas() => FitAtlasRequested?.Invoke();

    public void OpenAtlasEvent(int eventId) => Dispatcher.UIThread.Post(() => _openEventMap(eventId));

    [RelayCommand]
    private void OpenUndatedEvent(int eventId) => OpenAtlasEvent(eventId);

    private void RefreshAtlas()
    {
        if (_continuityData is not { } data)
        {
            Atlas = ContinuityAtlas.Empty;
            return;
        }

        var read = data.Events.SelectMany(e => e.Members).Where(m => m.ReadState == EventMapReadState.Read).Select(m => m.IssueId).ToHashSet();
        Atlas = ContinuityAtlasBuilder.Build(data, _hiddenEvents, read.Contains);
    }
}
