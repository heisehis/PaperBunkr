using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

[Collection("UiSettingsStore")]
public class UiSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-ui-" + Guid.NewGuid().ToString("N"));

    public UiSettingsStoreTests()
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
    public void WithNoFile_EverythingDefaultsOn()
    {
        var settings = UiSettingsStore.Current;

        Assert.True(settings.ThemedTitleBar);
        Assert.True(settings.HoldToastsWhileReading);
    }

    [Fact]
    public void Update_PersistsAndRaisesChangedOnce()
    {
        int raised = 0;
        void Handler(UiSettings _) => raised++;
        UiSettingsStore.Changed += Handler;
        try
        {
            UiSettingsStore.Update(s => s with { ThemedTitleBar = false });
            UiSettingsStore.Update(s => s with { ThemedTitleBar = false });

            Assert.Equal(1, raised);
            UiSettingsStore.UseFile(Path.Combine(_dir, "ui-settings.json"));
            Assert.False(UiSettingsStore.Current.ThemedTitleBar);
            Assert.True(UiSettingsStore.Current.HoldToastsWhileReading);
        }
        finally
        {
            UiSettingsStore.Changed -= Handler;
        }
    }

    [Fact]
    public void ACorruptFile_FallsBackToDefaults()
    {
        File.WriteAllText(Path.Combine(_dir, "ui-settings.json"), "{ not json");
        UiSettingsStore.UseFile(Path.Combine(_dir, "ui-settings.json"));

        Assert.True(UiSettingsStore.Current.ThemedTitleBar);
    }

    [Theory]
    [InlineData("library", "Library")]
    [InlineData("reader", "Library")]
    [InlineData("bookReader", "Books")]
    [InlineData("smart", "Smart Lists")]
    [InlineData("events", "Continuity")]
    [InlineData("compare", "Compare")]
    public void ScreenTitle_NamesTheScreenTheUserIsOn(string screen, string expected) =>
        Assert.Equal(expected, MainViewModel.ScreenTitle(screen));
}
