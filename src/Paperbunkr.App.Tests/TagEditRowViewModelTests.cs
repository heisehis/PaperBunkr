using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests;

public class TagEditRowViewModelTests
{
    [Fact]
    public void SetWeightCommand_SetsWeightAndWeightText()
    {
        var row = new TagEditRowViewModel("Superhero", category: null, IssueTagWeight.Unset);

        row.SetWeightCommand.Execute(IssueTagWeight.Defining);

        Assert.Equal(IssueTagWeight.Defining, row.Weight);
        Assert.Equal("Defining", row.WeightText);
    }

    [Fact]
    public void SetWeightCommand_CanRoundTripThroughAllValues()
    {
        var row = new TagEditRowViewModel("Cosmic Horror", category: "Theme", IssueTagWeight.Unset);

        foreach (var weight in Enum.GetValues<IssueTagWeight>())
        {
            row.SetWeightCommand.Execute(weight);
            Assert.Equal(weight, row.Weight);
        }
    }
}
