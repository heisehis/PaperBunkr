using Avalonia;
using System;
using System.Linq;
using System.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;

namespace Paperbunkr.App;

sealed class Program
{
    private const string RunningMutexName = "Paperbunkr_App_Running";
    private static Mutex? _runningMutex;

    [STAThread]
    public static void Main(string[] args)
    {
        DiagnosticsService.Install();

        if (args.Length > 0 && (args[0] == "--register-file-associations" || args[0] == "--unregister-file-associations"))
        {
            bool associate = args[0] == "--register-file-associations";
            var requestedExtensions = args.Length > 1
                ? args[1..]
                : FileAssociationService.ComicAssociationExtensions
                    .Concat(FileAssociationService.BookAssociationExtensions)
                    .ToArray();
            var fileAssociationService = new FileAssociationService();
            fileAssociationService.SetComicAssociationsFor(requestedExtensions, associate);
            fileAssociationService.SetBookAssociationsFor(requestedExtensions, associate);

            new ThumbnailHandlerService().ReapplyAfterAssociationChange();

            return;
        }

        if (args.Length > 0 && (args[0] == "--register-thumbnails" || args[0] == "--unregister-thumbnails"))
        {
            var thumbnails = new ThumbnailHandlerService();
            try
            {
                if (args[0] == "--unregister-thumbnails")
                {
                    thumbnails.DisableAll();
                }
                else
                {
                    thumbnails.SetEnabled(args.Length > 1 ? args[1..] : thumbnails.UnownedExtensions(), enabled: true);
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
            }

            return;
        }

        try
        {
            _runningMutex = new Mutex(initiallyOwned: false, @"Global\" + RunningMutexName);
        }
        catch (Exception)
        {
            try { _runningMutex = new Mutex(initiallyOwned: false, RunningMutexName); }
            catch (Exception) {  }
        }

        SingleInstance.Current = SingleInstance.Create();
        if (!SingleInstance.Current.IsPrimary && SingleInstance.Current.TryForward(args, TimeSpan.FromSeconds(2)))
        {
            return;
        }

        IconProvider.Current
            .Register<FontAwesomeIconProvider>()
            .Register<MaterialDesignIconProvider>();

        var (graphics, source) = GraphicsBootstrap.Resolve();
        DiagnosticsService.LogMilestone(
            $"Render backend requested: {graphics.Backend} preferNativeOpenGl={graphics.PreferNativeOpenGl} (source: {source}); "
            + $"rendering-mode chain [{string.Join(", ", GraphicsBootstrap.ToRenderingModes(graphics))}]; "
            + "composition [WinUIComposition, DirectComposition, RedirectionSurface]");

        var bootstrapDecision = BootstrapSentinel.Evaluate(ReleaseVersion.Current);
        DiagnosticsService.LogMilestone($"Bootstrap sentinel decision: {bootstrapDecision}");

        if (bootstrapDecision == BootstrapDecision.GiveUp)
        {
            SafeModeNotice.ShowGiveUpMessageBox(DiagnosticsService.LogDirectory);
            BootstrapSentinel.ResetAfterGiveUp();
            return;
        }

        if (bootstrapDecision == BootstrapDecision.SafeMode)
        {
            graphics = graphics with { Backend = RenderBackend.Software };
            SafeModeState.Active = true;
            DiagnosticsService.LogMilestone("Safe mode: forcing Software rendering for this launch.");
        }

        BootstrapSentinel.Record(ReleaseVersion.Current);

        try
        {
            BuildAvaloniaApp(graphics).StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            DiagnosticsService.LogMilestone("Process exiting.");
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => BuildAvaloniaApp(GraphicsConfig.Default);

    public static AppBuilder BuildAvaloniaApp(GraphicsConfig graphics)
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .With(new SkiaOptions { MaxGpuResourceSizeBytes = Paperbunkr.App.Services.Performance.ImageMemoryBudget.GpuCacheBytes })
            .With(new Win32PlatformOptions
            {
                RenderingMode = GraphicsBootstrap.ToRenderingModes(graphics),
                OverlayPopups = true,
                CompositionMode = new[]
                {
                    Win32CompositionMode.WinUIComposition,
                    Win32CompositionMode.DirectComposition,
                    Win32CompositionMode.RedirectionSurface,
                },
            })
            .LogToTrace();
}
