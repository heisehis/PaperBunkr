using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using static Paperbunkr.App.Tests.FocusTestHarness;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class EmptyStateTests
{
    [Fact]
    public void AnEmptyState_ShowsIllustration_Title_Reason_AndOneAction()
    {
        PinnedThread.Run(() =>
        {
            Theming.FoundationStyleTests.WithFoundation("default", () =>
            {
                using var styles = AppStyles();
                using var tokens = AppResources();
                int clicks = 0;
                var kinds = Enum.GetValues<EmptyIllustrationKind>();
                var panel = new WrapPanel { Width = 1100 };
                foreach (var kind in kinds)
                {
                    panel.Children.Add(new EmptyState
                    {
                        Width = 260,
                        Kind = kind,
                        Title = $"{kind} title",
                        Reason = "Why it is empty, in one line.",
                        ActionText = "Do something",
                        ActionCommand = new RelayCommandStub(() => clicks++),
                    });
                }

                var window = new Window { Width = 1120, Height = 700, Content = new ScrollViewer { Content = panel } };
                window.Show();
                RunLayout(window);

                var states = window.GetVisualDescendants().OfType<EmptyState>().ToList();
                Assert.Equal(kinds.Length, states.Count);
                Assert.All(states, s => Assert.Single(s.GetVisualDescendants().OfType<EmptyIllustration>()));
                var button = window.GetVisualDescendants().OfType<Button>().First();
                Assert.True(button.IsVisible);
                button.Command!.Execute(null);
                Assert.Equal(1, clicks);

                string? folder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                    using var bitmap = new RenderTargetBitmap(new PixelSize(1120, 700));
                    bitmap.Render(window);
                    bitmap.Save(Path.Combine(folder, "empty-states.png"), PngBitmapEncoderOptions.Default);
                }

                window.Close();
            });
            return 0;
        });
    }

    private sealed class RelayCommandStub : System.Windows.Input.ICommand
    {
        private readonly Action _run;

        public RelayCommandStub(Action run) => _run = run;

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => _run();
    }
}
