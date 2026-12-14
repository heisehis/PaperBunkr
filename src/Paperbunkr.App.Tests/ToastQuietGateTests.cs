using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

[Collection("UiSettingsStore")]
public class ToastQuietGateTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-quiet-" + Guid.NewGuid().ToString("N"));

    public ToastQuietGateTests()
    {
        Directory.CreateDirectory(_dir);
        UiSettingsStore.UseFile(Path.Combine(_dir, "ui-settings.json"));
    }

    public void Dispose()
    {
        UiSettingsStore.UseFile(null);
        Directory.Delete(_dir, true);
    }

    [Fact]
    public void WhileReading_NonErrorToastsAreHeld_AndFlushOnLeaving()
    {
        var vm = new MainViewModel();
        var shown = new List<ToastRequest>();
        vm.ToastRequested += shown.Add;

        vm.CurrentScreen = "bookReader";
        vm.ShowToastForTests(new ToastRequest("Scan finished"));
        vm.ShowToastForTests(new ToastRequest("Could not read 2 files", Severity: ToastSeverity.Error));

        Assert.Single(shown);
        Assert.Equal(ToastSeverity.Error, shown[0].Severity);
        Assert.Equal(1, vm.HeldToastCount);

        vm.CurrentScreen = "library";

        Assert.Equal(2, shown.Count);
        Assert.Equal("Scan finished", shown[1].Title);
        Assert.Equal(0, vm.HeldToastCount);
    }

    [Fact]
    public void WithTheSettingOff_NothingIsHeld()
    {
        UiSettingsStore.Update(s => s with { HoldToastsWhileReading = false });
        var vm = new MainViewModel();
        var shown = new List<ToastRequest>();
        vm.ToastRequested += shown.Add;

        vm.CurrentScreen = "reader";
        vm.ShowToastForTests(new ToastRequest("Scan finished"));

        Assert.Single(shown);
        Assert.Equal(0, vm.HeldToastCount);
    }
}
