using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

public class WelcomeLooksTests
{
    [Fact]
    public void ThePicker_OffersFourLooks_AndApplyingOneAppliesItsThemeKey()
    {
        var applied = new List<string>();
        var vm = new WelcomeOverlayViewModel(new Paperbunkr.App.Services.FilePickerService(), () => { }, () => { }, () => { }, () => { }, applied.Add);

        Assert.Equal(new[] { "default", "newsprint:paper", "arcade:dark", "blueprint:cyanotype" }, vm.Looks.Select(l => l.Key));
        vm.Looks[2].Apply.Execute(null);

        Assert.Equal(new[] { "arcade:dark" }, applied);
        Assert.Equal("arcade:dark", vm.ActiveLookKey);
    }
}
