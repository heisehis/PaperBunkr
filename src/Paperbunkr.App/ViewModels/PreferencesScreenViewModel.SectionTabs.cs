using System;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    public static class ReaderTabKeys
    {
        public const string Pages = "pages";
        public const string Controls = "controls";
        public const string Image = "image";
        public const string Comfort = "comfort";
        public const string Profiles = "profiles";
    }

    public SettingsTabs ReaderTabs { get; } = new(new SettingsTabItem[]
    {
        new(ReaderTabKeys.Pages, "Pages"),
        new(ReaderTabKeys.Controls, "Controls"),
        new(ReaderTabKeys.Image, "Image"),
        new(ReaderTabKeys.Comfort, "Comfort"),
        new(ReaderTabKeys.Profiles, "Profiles"),
    });

    private void RevealSubTab(string anchorKey)
    {
        if (anchorKey.StartsWith("connections.", StringComparison.Ordinal))
        {
            RevealConnectionAnchor(anchorKey);
            return;
        }

        if (anchorKey.StartsWith("library.", StringComparison.Ordinal))
        {
            LibraryTabs.Select(LibraryTabForAnchor(anchorKey));
            RevealLibraryHealthAnchor(anchorKey);
            return;
        }

        var entry = PreferenceIndex.Find(anchorKey);
        if (entry?.SubTab is not { } tab)
        {
            return;
        }

        switch (entry.Section)
        {
            case PreferencesSection.Reader:
                ReaderTabs.Select(tab);
                break;
            case PreferencesSection.Appearance:
                AppearanceTabs.Select(tab);
                break;
            case PreferencesSection.OrganizeScrape:
                OrganizeScrape.Tabs.Select(tab);
                break;
            case PreferencesSection.Library:
                LibraryTabs.Select(tab);
                break;
            case PreferencesSection.About:
                AboutTabs.Select(tab);
                break;
        }
    }
}
