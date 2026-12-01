using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Avalonia.Android;
using Avalonia.Threading;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.Android;

/// <summary>
/// The single activity. Rotation, resizing (split screen, tablets, foldables) and dark-mode switches are handled in place
/// instead of recreating the activity, so the reader keeps its page and decoded bitmaps. Lifecycle (plan Step 8): stopping saves the
/// reading position and frees bitmaps, starting again decodes them, and the system's memory warnings reach the same handler
/// (<see cref="AppLifecycle"/>). After the process has been killed in the background, a cold start opens the library.
/// </summary>
[Activity(
    Label = "Paperbunkr",
    Theme = "@style/Paperbunkr.Theme",
    Icon = "@drawable/icon",
    MainLauncher = true,
    Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode | ConfigChanges.KeyboardHidden)]
public sealed class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        App.DisplayVersion ??= ReadVersion();
        base.OnCreate(savedInstanceState);
        ApplyDisplaySettings(Resources?.Configuration);
        SystemBars.AppearanceChanged += OnSystemBarsAppearance;
        OnSystemBarsAppearance(SystemBars.IsLight);
    }

    protected override void OnDestroy()
    {
        SystemBars.AppearanceChanged -= OnSystemBarsAppearance;
        base.OnDestroy();
    }

    /// <summary>Dark bar icons over the light palette, light ones over the dark; no contrast scrim (the shell draws the colour).</summary>
    private void OnSystemBarsAppearance(bool light) => RunOnUiThread(() =>
    {
        if (Window is not { } window)
            return;
        // Edge-to-edge here came with FLAG_TRANSLUCENT_STATUS/NAVIGATION (dumpsys: fl=8d810100), and with those Android draws its own
        // semi-transparent scrim behind the bars: invisible on the dark palette, a grey band on the light one. Draw the bars'
        // backgrounds ourselves instead, transparent, and keep laying out behind them (the shell pads by the safe area).
        window.ClearFlags(global::Android.Views.WindowManagerFlags.TranslucentNavigation | global::Android.Views.WindowManagerFlags.TranslucentStatus);
        window.AddFlags(global::Android.Views.WindowManagerFlags.DrawsSystemBarBackgrounds);
        AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window, false);
#pragma warning disable CA1422 // obsolete on API 35, where edge-to-edge bars are transparent anyway
        window.SetStatusBarColor(global::Android.Graphics.Color.Transparent);
        window.SetNavigationBarColor(global::Android.Graphics.Color.Transparent);
#pragma warning restore CA1422
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            window.NavigationBarContrastEnforced = false;
        var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView!);
        if (controller is null)
            return;
        controller.AppearanceLightStatusBars = light;
        controller.AppearanceLightNavigationBars = light;
        Console.WriteLine($"[Paperbunkr] system bars: {(light ? "light" : "dark")} palette");
    });

    protected override void OnResume()
    {
        base.OnResume();
        // "Remove animations" can change while the app is in the background.
        ApplyDisplaySettings(Resources?.Configuration);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplyDisplaySettings(newConfig); // font size is a configuration change (the activity isn't recreated: see ConfigChanges)
    }

    /// <summary>
    /// Android's font scale (Avalonia applies display density only, so the shell scales its type tokens itself, design §4) and
    /// the animator duration scale (0 = "Remove animations": the shell drops movement and only fades, design §4 Motion).
    /// </summary>
    private void ApplyDisplaySettings(Configuration? configuration)
    {
        float fontScale = configuration?.FontScale ?? 1f;
        float animatorScale = global::Android.Provider.Settings.Global.GetFloat(ContentResolver, global::Android.Provider.Settings.Global.AnimatorDurationScale, 1f);
        Dispatcher.UIThread.Post(() =>
        {
            if (global::Avalonia.Application.Current is { } app)
                FontScale.Apply(app, fontScale);
            MotionPolicy.Reduced = animatorScale == 0f;
            Console.WriteLine($"[Paperbunkr] display: font scale {fontScale:0.##}, animator scale {animatorScale:0.##}, "
                + $"motion {(MotionPolicy.Reduced ? "reduced" : "full")}");
        });
    }

    private string? ReadVersion()
    {
        try
        {
            var info = PackageManager?.GetPackageInfo(PackageName ?? string.Empty, 0);
            if (info is null)
                return null;
#pragma warning disable CA1422 // VersionCode is the only code below API 28
            long code = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
#pragma warning restore CA1422
            return $"{info.VersionName} ({code})";
        }
        catch (PackageManager.NameNotFoundException)
        {
            return null;
        }
    }

    protected override void OnStop()
    {
        AppLifecycle.Current?.OnBackground();
        base.OnStop();
    }

    protected override void OnStart()
    {
        base.OnStart();
        AppLifecycle.Current?.OnForeground();
    }

    public override void OnTrimMemory(TrimMemory level)
    {
        base.OnTrimMemory(level);
        AppLifecycle.Current?.OnTrimMemory(
            uiHiddenOrWorse: level >= TrimMemory.UiHidden,
            critical: level == TrimMemory.RunningCritical || level >= TrimMemory.Complete);
    }
}
