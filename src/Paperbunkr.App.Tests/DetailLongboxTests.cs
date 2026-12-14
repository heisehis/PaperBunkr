using System.Collections.Generic;
using System.Linq;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.App.Tests;

public class DetailLongboxTests
{
    private static TagPillViewModel Pill(string value, string? category = null, IssueTagWeight weight = IssueTagWeight.Unset, bool spoiler = false) =>
        new(value, category, weight, _ => { }, null) { IsSpoiler = spoiler };

    private static CreditsTagsViewModel Panel(IReadOnlyList<TagPillViewModel> genres, IReadOnlyList<TagPillViewModel> tags, IReadOnlyList<TagPillViewModel>? characters = null)
    {
        var panel = new CreditsTagsViewModel();
        panel.Load([], [], genres, tags, [], characters ?? [], [], []);
        return panel;
    }

    [Fact]
    public void Categories_FollowThePath_AndShareSubGroups()
    {
        var panel = Panel(
            [Pill("Action")],
            [
                Pill("Murder", "Activities > Crimes"),
                Pill("Gangs", "Activities > Crimes"),
                Pill("Swordplay", "Activities > Physical"),
                Pill("Revenge", "Themes"),
                Pill("Loose"),
            ]);

        Assert.Equal(["Genres", "Themes", "Activities", "Tags"], panel.Categories.Select(c => c.Title));
        var activities = panel.Categories.Single(c => c.Title == "Activities");
        var crimes = Assert.Single(activities.SubGroups);
        Assert.Equal("Crimes", crimes.Title);
        Assert.Equal(["Gangs", "Murder"], crimes.Chips.Select(c => c.Value));
        Assert.Equal("Physical", Assert.Single(activities.Chips).Parent);
    }

    [Fact]
    public void WeightFilter_HidesLighterTags()
    {
        var panel = Panel([], [Pill("Core one", "Themes", IssueTagWeight.Core), Pill("Light one", "Themes", IssueTagWeight.Incidental)]);

        panel.SetFilterCommand.Execute("Defining");

        Assert.Equal(["Core one"], panel.Categories.Single().Chips.Select(c => c.Value));
    }

    [Fact]
    public void Spoilers_StayBlurredAndOutOfTheShortList_UntilShown()
    {
        var spoiler = Pill("The twist", "Themes", IssueTagWeight.Core, spoiler: true);
        var panel = Panel([Pill("Action")], [spoiler]);

        Assert.True(spoiler.IsBlurred);
        Assert.DoesNotContain(spoiler, panel.ShortTags);
        Assert.Equal("Show 1 spoiler", panel.SpoilerLabel);

        panel.ToggleSpoilersCommand.Execute(null);

        Assert.False(spoiler.IsBlurred);
    }

    [Fact]
    public void ShortCharacterList_IsCapped_AndCountsTheRest()
    {
        var panel = Panel([], [], Enumerable.Range(1, 9).Select(i => Pill($"Hero {i}")).ToList());

        Assert.Equal(CreditsTagsViewModel.CharacterCap, panel.ShortCharacters.Count);
        Assert.Equal("+4 more", panel.MoreCharactersLabel);
    }

    [Theory]
    [InlineData("Activities > Crimes > Gangs", "Gangs", "Activities > Crimes")]
    [InlineData("Setting > Pirates", "Pirates", "Setting")]
    [InlineData("Time Skip", "Time Skip", "Time Skip")]
    [InlineData(null, "Anything", "Uncategorized")]
    public void NamePath_KeepsTheWholeCategoryWithoutTheTag(string? path, string name, string expected) =>
        Assert.Equal(expected, TagCategoryPath.FromNamePath(path, name));

    [Theory]
    [InlineData("Activities > Crimes", "Activities", true)]
    [InlineData("Activities", "Activities > Crimes", false)]
    [InlineData("Themes > Kinship", "Activities", false)]
    [InlineData("Themes", "Uncategorized", true)]
    public void MoreSpecificPath_ReplacesAShallowerOne(string incoming, string current, bool expected) =>
        Assert.Equal(expected, TagCategoryPath.IsMoreSpecific(incoming, current));

    [Fact]
    public void CommandBox_ShowsThisScreensCommandsBeforeAnythingIsTyped()
    {
        var index = new List<QuickOpenEntry>
        {
            new(QuickOpenKind.Action, null, "Mark all read", "Series", "Checkmark", null, "detail.markread"),
            new(QuickOpenKind.Screen, null, "Home", null, "Home", null, "home"),
        };

        var shown = QuickOpenMatcher.Rank(string.Empty, index);

        Assert.Equal("Mark all read", shown[0].Primary);
    }
}
