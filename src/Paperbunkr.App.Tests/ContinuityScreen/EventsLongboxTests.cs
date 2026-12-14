using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls.EventWeave;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.ContinuityScreen;
using Paperbunkr.App.Tests.Theming;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Tests.ContinuityScreen;

[Collection(nameof(AvaloniaTestCollection))]
public class EventsLongboxTests : ContinuityScreenTestBase
{
    private static StoryNode Node(int issue, int series, EventMembershipRole role, bool read = false) =>
        new(issue, issue, series, $"Series {series}", issue.ToString(), role, read, false, false, null, 2000);

    [Fact]
    public void Beats_StartAtEachMainIssue_AndTakeTheTieInsThatFollow()
    {
        var beats = EventStory.Beats(new[]
        {
            Node(1, 1, EventMembershipRole.Prologue),
            Node(2, 1, EventMembershipRole.Core),
            Node(3, 2, EventMembershipRole.TieIn),
            Node(4, 3, EventMembershipRole.Optional),
            Node(5, 1, EventMembershipRole.Core),
        });

        Assert.Equal(new[] { 1, 2, 5 }, beats.Select(b => b.Lead.IssueId));
        Assert.Equal(new[] { 3, 4 }, beats[1].Others.Select(n => n.IssueId));
    }

    [Fact]
    public void Weave_PutsTheMainSeriesInTheMiddle_AndFindsTheNextUnread()
    {
        var nodes = new[]
        {
            Node(1, 9, EventMembershipRole.Core, read: true),
            Node(2, 4, EventMembershipRole.TieIn),
            Node(3, 5, EventMembershipRole.TieIn),
        };

        var lanes = EventStory.Lanes(nodes);
        var points = EventStory.Points(nodes, lanes, 0, 100, 0, 100);

        Assert.Equal(9, lanes[1].SeriesId);
        Assert.Equal(1, EventStory.NextUp(nodes));
        Assert.Equal(50, points[0].Y);
        Assert.Equal(new[] { 0d, 50d, 100d }, points.Select(p => p.X));
        Assert.Equal(2, EventStory.Nearest(points, 90));
    }

    [Fact]
    public void Rail_PutsPinnedEventsFirst_ThenTheOnesBeingRead()
    {
        int read = SeedIssue("Reading series", "1", year: 2000);
        SeedEvent("Beta", null, null, read, SeedIssue("Reading series b", "2", year: 2000));
        SeedEvent("Alpha", null, null, SeedIssue("Quiet series", "1", year: 2000));
        int pinned = SeedEvent("Gamma", null, null, SeedIssue("Pinned series", "1", year: 2000));
        MarkRead(read);
        using (var context = PaperbunkrDb.CreateContext())
        {
            context.StoryEvents.Find(pinned)!.IsPinned = true;
            context.SaveChanges();
        }

        var vm = CreateScreen();
        vm.ShowKindCommand.Execute("Events");

        Assert.Equal(new[] { "Gamma", "Beta", "Alpha" }, vm.RailItems.Select(r => r.Name));
    }

    [Fact]
    public void Wall_GroupsByProgress_AndSearches()
    {
        int done = SeedIssue("Done series", "1", year: 2000);
        SeedEvent("Finished one", null, null, done);
        SeedEvent("Fresh one", null, null, SeedIssue("Fresh series", "1", year: 2000));
        MarkRead(done);
        var vm = CreateScreen();
        vm.ShowKindCommand.Execute("Events");
        vm.ToggleWallCommand.Execute(null);

        Assert.Equal(new[] { "Not started", "Finished" }, vm.WallGroups.Select(g => g.Name));

        vm.WallSearch = "fresh";

        Assert.Equal("Fresh one", Assert.Single(Assert.Single(vm.WallGroups).Tiles.Where(t => t.IsItem)).Name);
        Assert.True(vm.WallGroups[^1].Tiles[^1].IsNewTile);
    }

    [Fact]
    public void Delete_HidesTheEvent_UndoBringsItBack_AndCommitRemovesIt()
    {
        int id = SeedEvent("Doomed", null, null, SeedIssue("A series", "1", year: 2000));
        SeedEvent("Survivor", null, null, SeedIssue("B series", "1", year: 2000));
        var vm = CreateScreen();
        vm.LoadEvent(id);

        vm.RemoveCurrentCommand.Execute(null);
        Drain();

        Assert.DoesNotContain(vm.RailItems, r => r.Id == id);
        Assert.True(Exists(id));

        vm.UndoDeleteCommand.Execute(null);
        Drain();
        Assert.Equal(id, vm.ActiveEventId);

        vm.RemoveCurrentCommand.Execute(null);
        vm.CommitPendingDelete();
        Drain();
        Assert.False(Exists(id));

        static bool Exists(int eventId)
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.StoryEvents.Find(eventId) is not null;
        }
    }

    [Fact]
    public void TheSwitch_StartsOnContinuities_AndCastIsItsThirdChoice()
    {
        SeedRich();
        var vm = CreateScreen();
        vm.EnsureEventLoaded();
        Assert.True(vm.IsContinuityKind);
        Assert.Equal(0, vm.KindIndex);

        vm.ShowKindCommand.Execute("Cast");

        Assert.True(vm.IsCastKind);
        Assert.False(vm.IsContinuityKind);
        Assert.False(vm.IsEventsKind);
        Assert.False(vm.ShowRail);
        Assert.Equal(2, vm.KindIndex);

        vm.ShowKindCommand.Execute("Events");

        Assert.False(vm.IsCastKind);
        Assert.True(vm.IsEventsKind);
        Assert.Equal(1, vm.KindIndex);
    }

    [Fact]
    public void TheNewDialog_SwitchesKind_AndKeepsAName()
    {
        var dialog = new NewEventOrContinuityViewModel((_, _) => { }, () => { });
        dialog.Reset(NewEventOrContinuityViewModel.Kind.Event);

        dialog.ChooseKindCommand.Execute("Continuity");

        Assert.True(dialog.IsContinuity);
        Assert.Equal("New Continuity", dialog.Name);
        Assert.Equal("NEW CONTINUITY", dialog.Title);

        dialog.Name = "Earth-616";
        dialog.ChooseKindCommand.Execute("Event");

        Assert.False(dialog.IsContinuity);
        Assert.Equal("Earth-616", dialog.Name);
    }

    [Fact]
    public void Dialogs_RenderInTheLongboxLanguage()
    {
        if (Environment.GetEnvironmentVariable("PB_RENDER_OUT") is not { Length: > 0 })
        {
            return;
        }

        const string theme = "default";
        var (eventId, continuityId) = SeedRich();
        int shared;
        using (var context = PaperbunkrDb.CreateContext())
        {
            shared = context.ContinuityMemberships.Where(m => m.ContinuityId == continuityId).Select(m => m.SeriesId).First();
        }

        SeedContinuity("Kite Station", shared, SeedSeries("Salt and Static", ("1", 2005)));
        var screen = CreateScreen();
        screen.LoadContinuity(continuityId);
        var dialog = new NewEventOrContinuityViewModel((_, _) => { }, () => { });
        FoundationStyleTests.WithFoundation(theme, () =>
        {
            var view = new Views.ContinuityScreen { DataContext = screen };
            var window = new Window
            {
                Content = view, Width = 1302, Height = 768,
                Background = (Avalonia.Media.IBrush)Application.Current!.FindResource("PbSurface0Brush")!,
            };
            window.Show();
            try
            {
                void Layout()
                {
                    for (int i = 0; i < 4; i++)
                    {
                        window.UpdateLayout();
                        Drain();
                        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    }
                }

                void Snap(string name)
                {
                    Layout();
                    if (Environment.GetEnvironmentVariable("PB_RENDER_OUT") is not { Length: > 0 } output) return;
                    Directory.CreateDirectory(output);
                    using var bitmap = new RenderTargetBitmap(new PixelSize(1302, 768));
                    bitmap.Render(window);
                    bitmap.Save(Path.Combine(output, $"events-{theme}-dialog-{name}.png"), new PngBitmapEncoderOptions());
                }

                screen.ContinuityPage.ToggleCompareCommand.Execute(null);
                Layout();
                screen.ContinuityPage.CompareWithCommand.Execute(screen.ContinuityPage.OverlappingContinuities.FirstOrDefault());
                Snap("compare");
                screen.ContinuityPage.ToggleCompareCommand.Execute(null);

                screen.ContinuityPage.IsMetronSeriesBrowserOpen = true;
                Snap("metron");
                screen.ContinuityPage.ToggleMetronSeriesBrowserCommand.Execute(null);

                screen.LoadEvent(eventId);
                screen.SmartFill.Open(eventId);
                Snap("smartfill");
                screen.SmartFill.CloseCommand.Execute(null);

                dialog.Reset(NewEventOrContinuityViewModel.Kind.Event);
                var overlay = new Views.NewEventOrContinuityOverlay { DataContext = dialog };
                window.Content = new Grid { Children = { overlay } };
                Snap("new-basics");
                dialog.ChooseKindCommand.Execute("Continuity");
                Assert.True(dialog.IsContinuity);
                Snap("new-continuity");
                dialog.Stage = NewEventOrContinuityViewModel.SetupStage.Provider;
                Snap("new-source");
                dialog.Stage = NewEventOrContinuityViewModel.SetupStage.Review;
                Snap("new-review");
                var texts = overlay.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Contains("NEW CONTINUITY", texts);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Pin_IsSaved()
    {
        int id = SeedEvent("Pin me", null, null, SeedIssue("Pin series", "1", year: 2000));
        var vm = CreateScreen();
        vm.LoadEvent(id);

        vm.TogglePinCommand.Execute(null);

        using var context = PaperbunkrDb.CreateContext();
        Assert.True(context.StoryEvents.Find(id)!.IsPinned);
        Assert.True(vm.RailItems.Single(r => r.Id == id).IsPinned);
    }

    [Fact]
    public void DroppingAnIssueOnAnother_MovesItThere()
    {
        int a = SeedIssue("Move a", "1", year: 2000);
        int b = SeedIssue("Move b", "1", year: 2000);
        int c = SeedIssue("Move c", "1", year: 2000);
        var page = OpenEvent(SeedEvent("Order", null, null, a, b, c));

        page.MoveCardTo(page.CardFor(c)!, page.CardFor(a)!);
        Drain();

        Assert.Equal(new[] { c, a, b }, page.Story.Select(n => n.IssueId));
    }

    [Fact]
    public void LayoutChoice_IsRemembered()
    {
        int id = SeedEvent("Layouts", null, null, SeedIssue("Layout series", "1", year: 2000));
        OpenEvent(id).SetLayoutCommand.Execute("Rows");

        Assert.True(OpenEvent(id).IsRowsLayout);
    }

    private static (int Event, int Continuity) SeedRich()
    {
        var core = SeedSeries("Hollow King", ("0", 2007), ("1", 2007), ("2", 2007), ("3", 2007), ("4", 2007), ("5", 2008), ("6", 2008));
        var fleet = SeedSeries("The Glass Fleet", ("1", 2007), ("2", 2007), ("3", 2008), ("4", 2008));
        var ronin = SeedSeries("Neon Ronin", ("1", 2007), ("2", 2007), ("3", 2008), ("4", 2008));
        List<int> Ids(int series)
        {
            using var context = PaperbunkrDb.CreateContext();
            return context.Issues.Where(i => i.SeriesId == series).OrderBy(i => i.Id).Select(i => i.Id).ToList();
        }

        var k = Ids(core);
        var g = Ids(fleet);
        var n = Ids(ronin);
        int[] order = [k[0], k[1], g[0], n[0], k[2], g[1], n[1], k[3], g[2], n[2], k[4], g[3], n[3], k[5], k[6]];
        int eventId = SeedEvent("The Eclipse War", new DateTime(2007, 3, 1), null, order);
        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var member in context.EventMemberships.Where(m => m.StoryEventId == eventId))
            {
                if (g.Contains(member.IssueId) || n.Contains(member.IssueId))
                {
                    member.Role = EventMembershipRole.TieIn;
                }
            }

            context.SaveChanges();
        }

        foreach (int id in order.Take(7))
        {
            MarkRead(id);
        }

        SeedEvent("Salt Throne", new DateTime(2005, 1, 1), null, SeedIssue("Salt and Static", "1", year: 2005), SeedIssue("Salt and Static b", "2", year: 2005));
        SeedEvent("Night of the Lanterns", new DateTime(2010, 1, 1), null, SeedIssue("Last Lantern", "1", year: 2010));
        return (eventId, SeedContinuity("Harbor Prime", core, fleet, ronin));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    public void Screen_RendersEveryView_At1366x768(string theme)
    {
        var (eventId, continuityId) = SeedRich();
        var screen = CreateScreen();
        screen.LoadEvent(eventId);
        FoundationStyleTests.WithFoundation(theme, () =>
        {
            var view = new Views.ContinuityScreen { DataContext = screen };
            var window = new Window
            {
                Content = view, Width = 1302, Height = 768,
                Background = (Avalonia.Media.IBrush)Application.Current!.FindResource("PbSurface0Brush")!,
            };
            window.Show();
            try
            {
                void Layout()
                {
                    for (int i = 0; i < 3; i++)
                    {
                        window.UpdateLayout();
                        Drain();
                        Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    }
                }

                void Snap(string name)
                {
                    Layout();
                    if (Environment.GetEnvironmentVariable("PB_RENDER_OUT") is not { Length: > 0 } output) return;
                    Directory.CreateDirectory(output);
                    using var bitmap = new RenderTargetBitmap(new PixelSize(1302, 768));
                    bitmap.Render(window);
                    bitmap.Save(Path.Combine(output, $"events-{theme}-{name}.png"), new PngBitmapEncoderOptions());
                }

                Snap("event");
                var weave = view.GetVisualDescendants().OfType<WeaveControl>().First(w => !w.Mini && w.IsEffectivelyVisible);
                Assert.Equal(15, weave.Points.Count);
                Assert.True(weave.Bounds.Width > 600, $"weave width {weave.Bounds.Width}");
                var texts = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Contains("THE ECLIPSE WAR", texts);
                Assert.Contains("BEAT 1", texts);

                screen.EventPage.SetLayoutCommand.Execute("Covers");
                Snap("covers");
                screen.EventPage.SetLayoutCommand.Execute("Rows");
                Snap("rows");
                screen.EventPage.SetLayoutCommand.Execute("Beats");
                screen.EventPage.ShowCardCommand.Execute(screen.EventPage.Cards[3]);
                Snap("panel");
                screen.EventPage.ClosePanelCommand.Execute(null);
                screen.EventPage.ToggleAddIssuesCommand.Execute(null);
                screen.EventPage.SearchQuery = "Ron";
                Snap("add");
                screen.EventPage.ToggleAddIssuesCommand.Execute(null);

                screen.ShowTabCommand.Execute("map");
                Snap("map");
                screen.EventPage.ToggleCardSelectionCommand.Execute(screen.EventPage.Cards[1]);
                screen.ShowTabCommand.Execute("order");
                Snap("selection");
                screen.EventPage.ClearCardSelectionCommand.Execute(null);
                screen.ShowTabCommand.Execute("timeline");
                Snap("timeline");
                screen.ShowTabCommand.Execute("order");

                screen.ToggleWallCommand.Execute(null);
                Snap("wall");
                Assert.NotEmpty(view.GetVisualDescendants().OfType<WeaveControl>().Where(w => w.Mini && w.IsEffectivelyVisible));
                screen.ToggleWallCommand.Execute(null);
                screen.ToggleReviewCommand.Execute(null);
                Snap("review");

                screen.LoadContinuity(continuityId);
                Snap("continuity");
                screen.ShowTabCommand.Execute("series");
                Snap("series");
            }
            finally { window.Close(); }
        });
    }
}
