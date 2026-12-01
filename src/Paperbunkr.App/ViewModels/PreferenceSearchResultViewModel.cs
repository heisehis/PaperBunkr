using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class PreferenceSearchResultViewModel
{
    public PreferenceSearchResultViewModel(PreferenceIndexEntry entry)
    {
        Entry = entry;
    }

    public PreferenceIndexEntry Entry { get; }

    public PreferencesSection Section => Entry.Section;

    public string AnchorKey => Entry.AnchorKey;

    public string Title => Entry.Title;

    public string GroupTitle => Entry.GroupTitle;

    public string SectionLabel => PreferencesSectionMeta.Label(Entry.Section);
}
