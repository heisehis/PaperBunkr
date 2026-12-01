using Android.App;
using Android.Runtime;
using Avalonia.Android;
using Paperbunkr.Mobile.Android.Storage;

namespace Paperbunkr.Mobile.Android;

[Application(Label = "Paperbunkr", Icon = "@drawable/icon")]
public class AndroidApp : AvaloniaAndroidApplication<App>
{
    protected AndroidApp(nint javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
        App.PlatformStorageFactory = provider => new AndroidPlatformStorage(global::Android.App.Application.Context, provider);
    }
}
