using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed record NeedsYouItem(string Title, string Detail, string Kind, PreferencesSection Section, string? TabKey)
{
    public bool IsWarn => Kind == "warn";

    public bool IsBad => Kind == "bad";

    public bool IsOk => Kind == "ok";
}

public partial class PreferencesScreenViewModel
{
    public ObservableCollection<NeedsYouItem> NeedsYouItems { get; } = new();

    public bool HasNeedsYou => NeedsYouItems.Count > 0;

    public bool HasLibraryAttention => NeedsReview.HasPendingItems;

    public bool HasConnectionsAttention => HasAttention;

    public bool HasPluginsAttention => Plugin.Packages.Any(p => p.IsPending);

    public bool HasUpdateAttention => UpdateCheckResultText?.StartsWith("Update available", StringComparison.Ordinal) == true;

    private void InitShell()
    {
        NeedsReview.PropertyChanged += (_, _) => RefreshNeedsYou();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(HasAttention) or nameof(UpdateCheckResultText) or nameof(AttentionText))
            {
                RefreshNeedsYou();
            }
        };
        Plugin.Packages.CollectionChanged += (_, _) => RefreshNeedsYou();
        InitHealthInbox();
        RefreshNeedsYou();
    }

    private void RefreshNeedsYou()
    {
        NeedsYouItems.Clear();
        if (NeedsReview.HasPendingItems)
        {
            NeedsYouItems.Add(new NeedsYouItem("Library Health", $"{NeedsReview.PendingCountLabel} to review", "warn", PreferencesSection.Library, null));
        }

        if (HasAttention)
        {
            NeedsYouItems.Add(new NeedsYouItem("Connections", AttentionTitle, "bad", PreferencesSection.Connections, null));
        }

        int pendingPlugins = Plugin.Packages.Count(p => p.IsPending);
        if (pendingPlugins > 0)
        {
            NeedsYouItems.Add(new NeedsYouItem("Plugins", pendingPlugins == 1 ? "1 restart to apply" : $"{pendingPlugins} restarts to apply", "warn", PreferencesSection.Plugins, null));
        }

        if (HasUpdateAttention)
        {
            NeedsYouItems.Add(new NeedsYouItem("Update", UpdateCheckResultText!["Update available: ".Length..], "ok", PreferencesSection.About, AboutTabKeys.Overview));
        }

        OnPropertyChanged(nameof(HasNeedsYou));
        OnPropertyChanged(nameof(HasLibraryAttention));
        OnPropertyChanged(nameof(HasConnectionsAttention));
        OnPropertyChanged(nameof(HasUpdateAttention));
        OnPropertyChanged(nameof(HasPluginsAttention));
    }

    [RelayCommand]
    private void OpenNeedsYou(NeedsYouItem? item)
    {
        if (item is null)
        {
            return;
        }

        ActiveSection = item.Section;
        if (item.Section == PreferencesSection.Library)
        {
            LibraryTabs.Select(LibraryTabKeys.Health);
        }

        if (item.TabKey is { } tab && item.Section == PreferencesSection.About)
        {
            AboutTabs.Select(tab);
        }
    }
}
