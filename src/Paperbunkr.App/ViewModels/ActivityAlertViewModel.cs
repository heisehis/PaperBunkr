using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class ActivityAlertViewModel
{
    public ActivityAlertViewModel(ActivityAlert alert, Action<Guid> dismiss, Action<ActivityLink> followLink)
    {
        Alert = alert;
        DismissCommand = new RelayCommand(() => Dispatcher.UIThread.Post(() => dismiss(alert.Id)));
        FollowLinkCommand = new RelayCommand(
            () => { if (alert.ActionLink is { } link) followLink(link); },
            () => alert.ActionLink is not null);
    }

    public ActivityAlert Alert { get; }

    public IRelayCommand DismissCommand { get; }

    public IRelayCommand FollowLinkCommand { get; }
}
