using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Paperbunkr.Mobile.Tests.HeadlessSession))]

namespace Paperbunkr.Mobile.Tests;

public static class HeadlessSession
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    private static HeadlessUnitTestSession Session => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(HeadlessSession).Assembly);

    public static Task RunAsync(Action action) => Session.Dispatch(action, CancellationToken.None);

    public static Task RunAsync(Func<Task> action) =>
        Session.Dispatch(async () =>
        {
            await action();
            return true;
        }, CancellationToken.None);
}
