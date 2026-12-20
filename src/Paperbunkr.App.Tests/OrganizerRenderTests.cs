using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Scraper;
using Paperbunkr.Data.Organizing;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class OrganizerRenderTests
{
    [Fact]
    public void ConflictAndProfileSelect_RenderOnTheDialogCard()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();

                var conflict = new FileConflictDialogView
                {
                    DataContext = new FileConflictDialogViewModel("Batman #3", "Batman #03.cbz", "C:/lib/Batman/Batman #03.cbz", _ => { })
                    {
                        Incoming = new ConflictFacts("Batman #3", 9_400_000, 30, new DateTime(2026, 11, 2), ".cbz"),
                        Existing = new ConflictFacts("Batman #03.cbz", 4_100_000, null, new DateTime(2025, 3, 9), ".cbr"),
                    },
                };
                var select = new ProfileSelectDialogView
                {
                    DataContext = new ProfileSelectDialogViewModel(new[]
                    {
                        new OrganizerProfile { Name = "Main library", BaseFolder = "D:/Comics", Mode = OrganizerMode.Move },
                        new OrganizerProfile { Name = "Phone copy", BaseFolder = "E:/Sync", Mode = OrganizerMode.Copy },
                    }, _ => { }),
                };

                foreach (var (view, name) in new (Control, string)[] { (conflict, "organizer-conflict.png"), (select, "organizer-select.png") })
                {
                    var window = new Window { Width = 640, Height = 560, Content = new DialogCard { Size = DialogSize.Medium, Content = view } };
                    window.Show();
                    RunLayout(window);
                    Snap(window, name);
                    window.Close();
                }
            });
            return 0;
        });
    }

    private static void Snap(Window window, string name)
    {
        string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)window.Width, (int)window.Height));
        bitmap.Render(window);
        bitmap.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
    }
}
