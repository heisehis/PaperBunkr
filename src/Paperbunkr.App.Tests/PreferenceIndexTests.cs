using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Paperbunkr.App.Models;
using Xunit;

namespace Paperbunkr.App.Tests;

public class PreferenceIndexTests
{
    private static readonly IReadOnlyDictionary<PreferencesSection, string> SectionFiles =
        new Dictionary<PreferencesSection, string>
        {
            [PreferencesSection.General] = "GeneralSection.axaml",
            [PreferencesSection.Appearance] = "AppearanceSection.axaml",
            [PreferencesSection.Library] = "LibrarySection.axaml",
            [PreferencesSection.Automation] = "AutomationSection.axaml",
            [PreferencesSection.Reader] = "ReaderSection.axaml",
            [PreferencesSection.KeyboardShortcuts] = "KeyboardShortcutsSection.axaml",
            [PreferencesSection.Connections] = "ConnectionsSection.axaml",
            [PreferencesSection.Acquisition] = "AcquisitionSection.axaml",
            [PreferencesSection.OrganizeScrape] = "OrganizeScrapeSection.axaml",
            [PreferencesSection.Plugins] = "PluginsSection.axaml",
            [PreferencesSection.Advanced] = "AdvancedSection.axaml",
            [PreferencesSection.About] = "AboutSection.axaml",
            [PreferencesSection.Sharing] = "SharingSection.axaml",
        };

    private static string PreferencesViewDir([CallerFilePath] string thisFile = "")
        => Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(thisFile)!, "..", "Paperbunkr.App", "Views", "Preferences"));

    private static string ReadSectionAxaml(PreferencesSection section)
        => File.ReadAllText(Path.Combine(PreferencesViewDir(), SectionFiles[section]));

    [Fact]
    public void EverySectionHasAResourceMapping()
    {
        foreach (PreferencesSection section in Enum.GetValues<PreferencesSection>())
        {
            Assert.True(SectionFiles.ContainsKey(section), $"No .axaml mapping for {section}");
        }
    }

    [Fact]
    public void EverySectionHasAtLeastOneIndexEntry()
    {
        foreach (PreferencesSection section in Enum.GetValues<PreferencesSection>())
        {
            if (section == PreferencesSection.Plugins)
            {
                continue;
            }

            Assert.Contains(PreferenceIndex.Entries, e => e.Section == section);
        }
    }

    [Fact]
    public void AnchorKeysAreUnique()
    {
        var dupes = PreferenceIndex.Entries
            .GroupBy(e => e.AnchorKey)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.Empty(dupes);
    }

    [Fact]
    public void EveryAppearanceEntryNamesARealAppearanceTab()
    {
        var keys = new[]
        {
            Paperbunkr.App.ViewModels.PreferencesScreenViewModel.AppearanceTabKeys.Theme,
            Paperbunkr.App.ViewModels.PreferencesScreenViewModel.AppearanceTabKeys.Personalize,
            Paperbunkr.App.ViewModels.PreferencesScreenViewModel.AppearanceTabKeys.Covers,
            Paperbunkr.App.ViewModels.PreferencesScreenViewModel.AppearanceTabKeys.Interface,
        };

        foreach (var entry in PreferenceIndex.Entries.Where(e => e.Section == PreferencesSection.Appearance))
        {
            Assert.Contains(entry.SubTab, keys);
        }

        Assert.Equal("personalize", PreferenceIndex.Entries.Single(e => e.AnchorKey == "appearance.personalize").SubTab);
        Assert.Equal("personalize", PreferenceIndex.Entries.Single(e => e.AnchorKey == "appearance.customize").SubTab);
    }

    [Fact]
    public void EveryEntryAnchorResolvesToATagInItsSection()
    {
        var generated = Paperbunkr.App.Services.Input.InputActions.Core.Select(i => i.Group).Distinct().Select(Paperbunkr.App.ViewModels.ShortcutGroupViewModel.TagFor).ToHashSet();
        foreach (var entry in PreferenceIndex.Entries)
        {
            string axaml = ReadSectionAxaml(entry.Section);
            if (entry.Section == PreferencesSection.KeyboardShortcuts && generated.Contains(entry.AnchorKey))
            {
                Assert.Contains("Tag=\"{Binding Tag}\"", axaml);
                continue;
            }

            Assert.True(
                axaml.Contains($"Tag=\"{entry.AnchorKey}\"", StringComparison.Ordinal),
                $"Anchor '{entry.AnchorKey}' ({entry.Section}/{entry.GroupTitle}) has no matching Tag in {SectionFiles[entry.Section]}");
        }
    }

    [Fact]
    public void EveryShortcutActionGroupHasAnIndexEntry_SoSearchCanJumpToIt()
    {
        var indexed = PreferenceIndex.Entries.Select(e => e.AnchorKey).ToHashSet();

        foreach (string group in Paperbunkr.App.Services.Input.InputActions.Core.Select(i => i.Group).Distinct())
        {
            string tag = Paperbunkr.App.ViewModels.ShortcutGroupViewModel.TagFor(group);
            Assert.True(indexed.Contains(tag), $"Shortcut group '{group}' (tag '{tag}') has no PreferenceIndex entry");
        }
    }
}
