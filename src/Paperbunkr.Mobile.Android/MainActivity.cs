using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Avalonia.Android;
using Avalonia.Threading;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.Android;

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

    private void OnSystemBarsAppearance(bool light) => RunOnUiThread(() =>
    {
        if (Window is not { } window)
            return;
        window.ClearFlags(global::Android.Views.WindowManagerFlags.TranslucentNavigation | global::Android.Views.WindowManagerFlags.TranslucentStatus);
        window.AddFlags(global::Android.Views.WindowManagerFlags.DrawsSystemBarBackgrounds);
        AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(window, false);
#pragma warning disable CA1422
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
        ApplyDisplaySettings(Resources?.Configuration);
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        ApplyDisplaySettings(newConfig);
    }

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
#pragma warning disable CA1422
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
