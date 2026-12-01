using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.ViewModels;

/// <summary>One option in a Settings choice sheet.</summary>
public sealed partial class ChoiceOptionViewModel : ObservableObject
{
    public ChoiceOptionViewModel(string label, object value, Action<ChoiceOptionViewModel> choose)
    {
        Label = label;
        Value = value;
        ChooseCommand = new RelayCommand(() => choose(this));
    }

    public string Label { get; }

    public object Value { get; }

    public IRelayCommand ChooseCommand { get; }

    [ObservableProperty]
    private bool isSelected;
}

/// <summary>A titled list of options shown in the bottom sheet; choosing one applies it and closes the sheet.</summary>
public sealed class ChoiceSheetViewModel
{
    public ChoiceSheetViewModel(string title, IEnumerable<(string Label, object Value)> options, object selected, Action<object> apply)
    {
        Title = title;
        foreach (var (label, value) in options)
            Options.Add(new ChoiceOptionViewModel(label, value, option =>
            {
                foreach (var o in Options)
                    o.IsSelected = ReferenceEquals(o, option);
                apply(option.Value);
                Chosen?.Invoke(this, EventArgs.Empty);
            }) { IsSelected = Equals(value, selected) });
    }

    /// <summary>Raised after any option is chosen, including the one already selected.</summary>
    public event EventHandler? Chosen;

    public string Title { get; }

    public ObservableCollection<ChoiceOptionViewModel> Options { get; } = new();
}

/// <summary>One third-party notice in About.</summary>
public sealed record LicenceNotice(string Name, string Licence);

/// <summary>
/// Settings (design §5, plan step 1.6): Appearance (theme), Reader defaults, Storage (thumbnail cache), About. Library folders
/// arrive with slice 2. Every value is stored in the database's <c>Settings</c> table straight away. Choices open in a bottom
/// sheet; clearing thumbnails asks first in a confirm card. Both close one dispatcher tick after the tap that closes them
/// (CLAUDE.md detach rule).
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ThemeService theme;
    private readonly ReaderPreferences reader;
    private readonly IThumbnailStore thumbnails;

    public SettingsViewModel(ThemeService theme, ReaderPreferences reader, IThumbnailStore thumbnails, string? version = null)
    {
        this.theme = theme ?? throw new ArgumentNullException(nameof(theme));
        this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
        this.thumbnails = thumbnails ?? throw new ArgumentNullException(nameof(thumbnails));
        keepScreenOn = reader.KeepScreenOn;
        AppVersion = version ?? typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "unknown";
        RefreshCacheSize();
    }

    public INavigationService? Navigation { get; set; }

    public string AppVersion { get; }

    /// <summary>What the Android APK ships, each with the licence from its package (checked in the NuGet cache, ui-evidence 1.6).</summary>
    public IReadOnlyList<LicenceNotice> Licences { get; } = new LicenceNotice[]
    {
        new("Avalonia (with Avalonia.Android and the Fluent theme)", "MIT"),
        new("SkiaSharp and HarfBuzzSharp", "MIT"),
        new("CommunityToolkit.Mvvm", "MIT"),
        new("Microsoft.Data.Sqlite", "MIT"),
        new("SQLitePCLRaw", "Apache-2.0"),
        new("SQLite", "Public domain"),
        new("AndroidX libraries (.NET for Android bindings)", "MIT and Apache-2.0"),
        new(".NET runtime and libraries", "MIT"),
        new("Fluent UI System Icons", "MIT"),
    };

    // ------------------------------------------------------------------ values shown on the rows

    public string ThemeText => Label(theme.Current);

    public string DirectionText => Label(reader.DefaultDirection);

    public string FitText => Label(reader.DefaultFit);

    public string PageTurnText => Label(reader.PageTurn);

    [ObservableProperty]
    private bool keepScreenOn;

    partial void OnKeepScreenOnChanged(bool value) => reader.KeepScreenOn = value;

    [ObservableProperty]
    private string cacheSizeText = string.Empty;

    [ObservableProperty]
    private string? statusMessage;

    // ------------------------------------------------------------------ the choice sheet

    [ObservableProperty]
    private ChoiceSheetViewModel? sheet;

    [ObservableProperty]
    private bool isSheetOpen;

    [RelayCommand]
    private void ChooseTheme() => OpenSheet(new ChoiceSheetViewModel("Theme",
        new (string, object)[] { ("Follow system", ThemePreference.System), ("Light", ThemePreference.Light), ("Dark", ThemePreference.Dark) },
        theme.Current, value =>
        {
            theme.SetPreference((ThemePreference)value);
            OnPropertyChanged(nameof(ThemeText));
        }));

    [RelayCommand]
    private void ChooseDirection() => OpenSheet(new ChoiceSheetViewModel("Reading direction",
        new (string, object)[] { (Label(ReadingDirection.LeftToRight), ReadingDirection.LeftToRight), (Label(ReadingDirection.RightToLeft), ReadingDirection.RightToLeft) },
        reader.DefaultDirection, value =>
        {
            reader.DefaultDirection = (ReadingDirection)value;
            OnPropertyChanged(nameof(DirectionText));
        }));

    [RelayCommand]
    private void ChooseFit() => OpenSheet(new ChoiceSheetViewModel("Page fit",
        new (string, object)[] { (Label(FitMode.FitPage), FitMode.FitPage), (Label(FitMode.FitWidth), FitMode.FitWidth), (Label(FitMode.Original), FitMode.Original) },
        reader.DefaultFit, value =>
        {
            reader.DefaultFit = (FitMode)value;
            OnPropertyChanged(nameof(FitText));
        }));

    [RelayCommand]
    private void ChoosePageTurn() => OpenSheet(new ChoiceSheetViewModel("Page turn",
        new (string, object)[] { (Label(PageTurnAnimation.None), PageTurnAnimation.None), (Label(PageTurnAnimation.Slide), PageTurnAnimation.Slide), (Label(PageTurnAnimation.Crossfade), PageTurnAnimation.Crossfade) },
        reader.PageTurn, value =>
        {
            reader.PageTurn = (PageTurnAnimation)value;
            OnPropertyChanged(nameof(PageTurnText));
        }));

    private void OpenSheet(ChoiceSheetViewModel choices)
    {
        // Choosing also closes the sheet, deferred one tick: the tap is still routing through the sheet's row.
        Sheet = choices;
        choices.Chosen += (_, _) => Dispatcher.UIThread.Post(() => IsSheetOpen = false);
        IsSheetOpen = true;
    }

    // ------------------------------------------------------------------ storage

    [ObservableProperty]
    private bool isClearConfirmOpen;

    [RelayCommand]
    private void AskClearThumbnails() => IsClearConfirmOpen = true;

    [RelayCommand]
    private void CancelClearThumbnails() => Dispatcher.UIThread.Post(() => IsClearConfirmOpen = false);

    [RelayCommand]
    private async Task ConfirmClearThumbnailsAsync()
    {
        Dispatcher.UIThread.Post(() => IsClearConfirmOpen = false);
        try
        {
            int removed = await thumbnails.ClearAsync();
            StatusMessage = removed == 0 ? "There were no thumbnails to clear." : "Thumbnails cleared. Covers are made again as you scroll.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = "Couldn't clear the thumbnails: " + ex.Message;
        }
        RefreshCacheSize();
    }

    private void RefreshCacheSize()
    {
        long used = thumbnails.SizeOnDisk();
        CacheSizeText = $"{Megabytes(used)} of {Megabytes(thumbnails.BudgetBytes)} used. Older covers are removed automatically.";
    }

    [RelayCommand]
    private void Close() => Navigation?.GoBack();

    // ------------------------------------------------------------------ labels

    private static string Megabytes(long bytes) => (bytes / (1024.0 * 1024.0)).ToString(bytes < 10 * 1024 * 1024 ? "0.0" : "0",
        System.Globalization.CultureInfo.CurrentCulture) + " MB";

    internal static string Label(ThemePreference value) => value switch
    {
        ThemePreference.Light => "Light",
        ThemePreference.Dark => "Dark",
        _ => "Follow system",
    };

    internal static string Label(ReadingDirection value) => value == ReadingDirection.RightToLeft ? "Right to left (manga)" : "Left to right";

    internal static string Label(FitMode value) => value switch
    {
        FitMode.FitPage => "Fit page",
        FitMode.Original => "Original size",
        _ => "Fit width",
    };

    internal static string Label(PageTurnAnimation value) => value switch
    {
        PageTurnAnimation.None => "None",
        PageTurnAnimation.Crossfade => "Crossfade",
        _ => "Slide",
    };
}
