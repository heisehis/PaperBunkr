using Android.App;
using Android.Runtime;
using Avalonia.Android;
using Paperbunkr.Mobile.Android.Storage;

namespace Paperbunkr.Mobile.Android;

/// <summary>The Android application object: builds the Avalonia app once per process (Avalonia 12 template shape).</summary>
[Application(Label = "Paperbunkr", Icon = "@drawable/icon")]
public class AndroidApp : AvaloniaAndroidApplication<App>
{
    protected AndroidApp(nint javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
        // Runs before Avalonia builds the App, so the shell's root page gets real storage.
        App.PlatformStorageFactory = provider => new AndroidPlatformStorage(global::Android.App.Application.Context, provider);
    }
}
