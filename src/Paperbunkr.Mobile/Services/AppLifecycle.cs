using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Services;

public sealed class AppLifecycle
{
    private readonly Func<object?> currentPage;

    public AppLifecycle(Func<object?> currentPage)
    {
        this.currentPage = currentPage ?? throw new ArgumentNullException(nameof(currentPage));
    }

    public static AppLifecycle? Current { get; set; }

    public bool IsInBackground { get; private set; }

    public void OnBackground()
    {
        IsInBackground = true;
        if (currentPage() is ReaderViewModel reader)
            reader.OnBackgrounded();
        Console.WriteLine("[Paperbunkr] lifecycle: background");
    }

    public void OnForeground()
    {
        if (!IsInBackground)
            return;
        IsInBackground = false;
        if (currentPage() is ReaderViewModel reader)
            reader.OnForegrounded();
        Console.WriteLine("[Paperbunkr] lifecycle: foreground");
    }

    public void OnTrimMemory(bool uiHiddenOrWorse, bool critical)
    {
        Console.WriteLine($"[Paperbunkr] lifecycle: trim memory (hidden={uiHiddenOrWorse}, critical={critical})");
        if (!uiHiddenOrWorse && !critical)
            return;
        if (currentPage() is ReaderViewModel reader)
        {
            reader.OnBackgrounded();
            if (!IsInBackground)
                reader.OnForegrounded();
        }
    }
}
