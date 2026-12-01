using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.Mobile.Controls;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.Tests;

/// <summary>Plan step 1.4: desktop-sized visuals inside 48 dp hit areas, Acknowledge/Reveal motion, reduced motion, and the
/// modal surfaces' back/close behaviour.</summary>
public class ControlFamilyTests
{
    private static (Window Window, Panel Root) Host(params Control[] children)
    {
        var root = new StackPanel();
        foreach (var child in children)
            root.Children.Add(child);
        var window = new Window { Content = root, Width = 412, Height = 915 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return (window, root);
    }

    private static Border Chrome(Button button) =>
        button.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Chrome");

    private static void Press(Button button, bool pressed) => ((IPseudoClasses)button.Classes).Set(":pressed", pressed);

    [Theory]
    [InlineData("primary", 40)]
    [InlineData("danger", 40)]
    [InlineData("secondary", 28)]
    [InlineData("ghost", 28)]
    [InlineData("filterChip", 28)]
    public Task Text_buttons_look_desktop_sized_inside_a_48dp_hit_area(string family, double visual) => HeadlessSession.RunAsync(() =>
    {
        var button = new Button { Classes = { family }, Content = "OK" };
        var (window, _) = Host(button);
        try
        {
            Assert.True(button.Bounds.Height >= 48, $"{family} hit area is {button.Bounds.Height} high");
            Assert.Equal(visual, Chrome(button).Bounds.Height);
            Assert.Equal(13, button.FontSize); // pbTextBody via the family
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Icon_buttons_draw_a_28dp_square_in_a_48dp_square() => HeadlessSession.RunAsync(() =>
    {
        var button = new Button { Classes = { "iconButton" }, Content = new PbIcon() };
        var (window, _) = Host(button);
        try
        {
            Assert.True(button.Bounds.Width >= 48 && button.Bounds.Height >= 48, $"icon button is {button.Bounds.Size}");
            Assert.Equal(new Size(28, 28), Chrome(button).Bounds.Size);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData("listRow")]
    [InlineData("tabBarItem")]
    public Task Rows_and_tab_items_are_at_least_48dp(string family) => HeadlessSession.RunAsync(() =>
    {
        var button = new Button { Classes = { family }, Content = new TextBlock { Text = "Row" } };
        var (window, _) = Host(button);
        try
        {
            Assert.True(button.Bounds.Height >= 48, $"{family} is {button.Bounds.Height} high");
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_press_scales_the_chrome_and_reduced_motion_removes_the_movement() => HeadlessSession.RunAsync(() =>
    {
        var normal = new Button { Classes = { "primary" }, Content = "Go" };
        var reduced = new Button { Classes = { "primary" }, Content = "Go" };
        var reducedRoot = new Border { Classes = { "motionReduced" }, Child = reduced };
        var (window, _) = Host(normal, reducedRoot);
        try
        {
            Press(normal, true);
            Press(reduced, true);
            window.UpdateLayout();

            // The styled (target) values; the Acknowledge transition animates towards them.
            var scaled = Chrome(normal).GetBaseValue(Visual.RenderTransformProperty).GetValueOrDefault();
            Assert.Equal(0.97, scaled!.Value.M11, 3);
            var still = Chrome(reduced).GetBaseValue(Visual.RenderTransformProperty).GetValueOrDefault();
            Assert.True(still is null || still.Value.IsIdentity, "reduced motion must not move the chrome");
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task MotionPolicy_puts_motionReduced_on_the_shell_root() => HeadlessSession.RunAsync(() =>
    {
        var root = new Border();
        bool before = MotionPolicy.Reduced;
        try
        {
            using var _ = MotionPolicy.Track(root);
            Assert.Equal(before, root.Classes.Contains("motionReduced"));
            MotionPolicy.Reduced = true;
            Assert.Contains("motionReduced", root.Classes);
            MotionPolicy.Reduced = false;
            Assert.DoesNotContain("motionReduced", root.Classes);
        }
        finally
        {
            MotionPolicy.Reduced = before;
        }
    });

    [Fact]
    public Task A_sheet_rises_in_and_under_reduced_motion_only_fades() => HeadlessSession.RunAsync(() =>
    {
        var sheet = new BottomSheet { Title = "Theme", Content = new Button { Classes = { "listRow" }, Content = "Light" } };
        var reducedSheet = new BottomSheet { Title = "Theme", Content = new Button { Classes = { "listRow" }, Content = "Light" } };
        var grid = new Grid { Children = { sheet, new Border { Classes = { "motionReduced" }, Child = reducedSheet } } };
        var window = new Window { Content = grid, Width = 412, Height = 915 };
        window.Show();
        try
        {
            var surface = sheet.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Surface");
            var reducedSurface = reducedSheet.GetVisualDescendants().OfType<Border>().First(b => b.Name == "PART_Surface");
            Assert.Equal(20, (surface.GetBaseValue(Visual.RenderTransformProperty).GetValueOrDefault())!.Value.M32, 3); // closed: 20 dp down
            var reducedStart = reducedSurface.GetBaseValue(Visual.RenderTransformProperty).GetValueOrDefault();
            Assert.True(reducedStart is null || reducedStart.Value.IsIdentity);

            sheet.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(":open", sheet.Classes);   // one tick after it became visible, so the Reveal has a start state
            sheet.IsOpen = false;
            Assert.DoesNotContain(":open", sheet.Classes);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task An_open_sheet_claims_back_closes_deferred_and_drops_its_registration_when_detached() => HeadlessSession.RunAsync(() =>
    {
        var nav = new NavigationService(new object());
        var sheet = new BottomSheet { Title = "Theme", NavigationService = nav, Content = new TextBlock { Text = "x" } };
        var window = new Window { Content = sheet };
        window.Show();
        try
        {
            sheet.IsOpen = true;
            Assert.True(sheet.HasBackRegistration);
            Assert.True(nav.CanGoBack);

            Assert.True(nav.GoBack());              // back claims it...
            Assert.True(sheet.IsOpen);              // ...and closes one tick later (detach rule)
            Dispatcher.UIThread.RunJobs();
            Assert.False(sheet.IsOpen);
            Assert.False(sheet.HasBackRegistration);
            Assert.False(nav.CanGoBack);

            sheet.IsOpen = true;
            Assert.True(sheet.HasBackRegistration);
            window.Content = null;                  // detached while still open
            Assert.False(sheet.HasBackRegistration);
            Assert.False(nav.CanGoBack);            // the next back press doesn't go to a dead control
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task A_confirm_cards_close_button_free_cancel_is_deferred_and_focus_returns() => HeadlessSession.RunAsync(() =>
    {
        var nav = new NavigationService(new object());
        var opener = new Button { Classes = { "secondary" }, Content = "Clear" };
        var cancel = new Button { Classes = { "ghost" }, Content = "Cancel" };
        var card = new ConfirmCard { Title = "Clear thumbnails?", NavigationService = nav, Content = cancel };
        cancel.Click += (_, _) => card.CloseDeferred();
        var window = new Window { Content = new Grid { Children = { opener, card } } };
        window.Show();
        try
        {
            opener.Focus();
            card.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(cancel.IsFocused);          // focus moved into the card

            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(card.IsOpen);               // not inside the click
            Dispatcher.UIThread.RunJobs();
            Assert.False(card.IsOpen);
            Assert.True(opener.IsFocused);          // and back to what had it
        }
        finally
        {
            window.Close();
        }
    });
}
