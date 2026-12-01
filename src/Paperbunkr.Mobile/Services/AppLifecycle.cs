using Paperbunkr.Mobile.ViewModels;

namespace Paperbunkr.Mobile.Services;

/// <summary>
/// The one place the app reacts to going to the background, coming back, and the system asking for memory (plan Step 8,
/// "Memory and streams"). Fed from two sides so neither has to be trusted alone: Avalonia's activatable lifetime
/// (<c>Deactivated</c>/<c>Activated</c>) and the Android activity's own <c>OnStop</c> / <c>OnTrimMemory</c>. Every call is idempotent.
/// The library's state needs nothing here: each change is written to <c>catalog.json</c> as it happens, so a process that is killed in
/// the background loses nothing but an unsaved page turn, which <see cref="OnBackground"/> flushes first.
/// </summary>
public sealed class AppLifecycle
{
    private readonly Func<object?> currentPage;

    public AppLifecycle(Func<object?> currentPage)
    {
        this.currentPage = currentPage ?? throw new ArgumentNullException(nameof(currentPage));
    }

    /// <summary>The running app's instance, for the Android head (null until the shell is up, and in tests that don't need it).</summary>
    public static AppLifecycle? Current { get; set; }

    public bool IsInBackground { get; private set; }

    /// <summary>App no longer visible: save the reading position at once and free decoded pages.</summary>
    public void OnBackground()
    {
        IsInBackground = true;
        if (currentPage() is ReaderViewModel reader)
            reader.OnBackgrounded();
        Console.WriteLine("[Paperbunkr] lifecycle: background");
    }

    /// <summary>Visible again: decode the reader's window again.</summary>
    public void OnForeground()
    {
        if (!IsInBackground)
            return;
        IsInBackground = false;
        if (currentPage() is ReaderViewModel reader)
            reader.OnForegrounded();
        Console.WriteLine("[Paperbunkr] lifecycle: foreground");
    }

    /// <summary>
    /// The system is short of memory. While the reader is visible, dropping its bitmaps would make the page flicker, so act only when
    /// the UI is hidden (free everything, like <see cref="OnBackground"/>) or memory is critical (free everything, then decode the
    /// visible window again).
    /// </summary>
    /// <param name="uiHiddenOrWorse">The level is <c>TRIM_MEMORY_UI_HIDDEN</c> or higher.</param>
    /// <param name="critical">The level is <c>TRIM_MEMORY_RUNNING_CRITICAL</c> or <c>TRIM_MEMORY_COMPLETE</c>.</param>
    public void OnTrimMemory(bool uiHiddenOrWorse, bool critical)
    {
        Console.WriteLine($"[Paperbunkr] lifecycle: trim memory (hidden={uiHiddenOrWorse}, critical={critical})");
        if (!uiHiddenOrWorse && !critical)
            return;
        if (currentPage() is ReaderViewModel reader)
        {
            reader.OnBackgrounded();
            if (!IsInBackground)
                reader.OnForegrounded(); // critical while visible: re-decode just the window
        }
    }
}
