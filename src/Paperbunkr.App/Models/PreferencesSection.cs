using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Models;

public enum PreferencesSection
{
    General,
    Appearance,
    Library,
    Automation,
    Reader,
    KeyboardShortcuts,
    Connections,
    Acquisition,

    OrganizeScrape,
    Plugins,
    Advanced,
    About,

    Sharing,
}

public static class PreferencesSectionMeta
{
    public static IReadOnlyList<PreferencesSection> Order { get; } = Enum.GetValues<PreferencesSection>();

    public static string Label(PreferencesSection section) => section switch
    {
        PreferencesSection.KeyboardShortcuts => "Keyboard shortcuts",
        PreferencesSection.OrganizeScrape => "Organize & scrape",
        _ => section.ToString(),
    };
}
