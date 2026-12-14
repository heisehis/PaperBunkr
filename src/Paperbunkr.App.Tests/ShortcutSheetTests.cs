using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

public class ShortcutSheetTests
{
    private static IInputService Service() => new InputService(InputActionCatalog.CreateWithCoreActions(), new MemoryKeymapStore());

    [Fact]
    public void TheSheet_ListsEverywhereKeys_IncludingItself()
    {
        var groups = ShortcutSheetBuilder.Build(Service(), "wanted");

        var row = groups.SelectMany(g => g.Rows).Single(r => r.Label == "Keyboard shortcuts");
        Assert.Equal("F1", row.Keys);
    }

    [Fact]
    public void ALibrarySheet_AddsLibraryKeys_ThatAnUnknownScreenDoesNot()
    {
        var library = ShortcutSheetBuilder.Build(Service(), "library").SelectMany(g => g.Rows).Count();
        var other = ShortcutSheetBuilder.Build(Service(), "nowhere").SelectMany(g => g.Rows).Count();

        Assert.True(library > other);
    }

    [Fact]
    public void ARemappedKey_ShowsItsNewText()
    {
        var service = Service();
        var action = new InputAction(InputActionIds.OpenShortcutSheet);
        service.SetBindings(action, new[] { InputBinding.ForKey(Avalonia.Input.Key.F2, Avalonia.Input.KeyModifiers.Control) });

        var row = ShortcutSheetBuilder.Build(service, "home").SelectMany(g => g.Rows).Single(r => r.Label == "Keyboard shortcuts");

        Assert.Contains("F2", row.Keys);
        Assert.Equal(row.Keys, ShortcutHints.Text(service, InputActionIds.OpenShortcutSheet));
    }

    [Fact]
    public void OpeningTheViewModel_FillsTitleAndGroups_AndCloseHidesIt()
    {
        var vm = new ShortcutSheetViewModel(Service, () => "library", () => "Library");

        vm.Open();

        Assert.True(vm.IsOpen);
        Assert.Equal("Keyboard shortcuts: Library", vm.Title);
        Assert.NotEmpty(vm.Groups);
        vm.CloseCommand.Execute(null);
        Assert.False(vm.IsOpen);
    }
}
