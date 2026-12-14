using Avalonia.Media;
using Paperbunkr.App.Models;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderPageContextMenuBuilderTests
{
    private static ReaderThumbnailSample MakeThumbnail() => new() { CoverBrush = Brushes.Gray };

    [Fact]
    public void Build_Thumbnail_ReturnsPageTypeRotateAndSpreadPositionSubmenus()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var entries = builder.Build(thumbnail);

        Assert.NotNull(entries);
        Assert.Equal(4, entries!.Count);
        Assert.Equal("Page Type", entries[0].Header);
        Assert.Equal("Rotate", entries[1].Header);
        Assert.Equal("Spread position", entries[2].Header);
        Assert.Equal("Report Bad Page…", entries[3].Header);
    }

    [Fact]
    public void Build_Thumbnail_ReportBadPage_TargetsThatThumbnail()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var report = builder.Build(thumbnail)!.Single(e => e.Header == "Report Bad Page…");

        Assert.Same(vm.ReportBadPageCommand, report.Command);
        Assert.Same(thumbnail, report.CommandParameter);
    }

    [Fact]
    public void Build_MainPage_OffersReportBadPage_WithNoParameter()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);

        var report = builder.Build(null)!.Single(e => e.Header == "Report Bad Page…");

        Assert.Same(vm.ReportBadPageCommand, report.Command);
        Assert.Null(report.CommandParameter);
    }

    [Fact]
    public void Build_Thumbnail_SpreadPositionSubmenuHasThreeOptions()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var entries = builder.Build(thumbnail);
        var spread = entries![2];

        Assert.NotNull(spread.Children);
        Assert.Equal(new[] { "Automatic", "Near side (leading)", "Far side (trailing)" }, spread.Children!.Select(c => c.Header));
        Assert.Same(vm.SetSpreadPositionNearCommand, spread.Children[1].Command);
        Assert.Same(thumbnail, spread.Children[1].CommandParameter);
    }

    [Fact]
    public void Build_Thumbnail_InContinuousMode_OmitsTheSpreadPositionSubmenu()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { }) { IsContinuousMode = true };
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var entries = builder.Build(thumbnail);

        Assert.NotNull(entries);
        Assert.Equal(3, entries!.Count);
        Assert.DoesNotContain(entries, e => e.Header == "Spread position");
    }

    [Fact]
    public void Build_Thumbnail_PageTypeSubmenuHasFourOptions()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var entries = builder.Build(thumbnail);
        var pageType = entries![0];

        Assert.NotNull(pageType.Children);
        Assert.Equal(new[] { "Story", "Cover", "Advertisement", "Deleted" }, pageType.Children!.Select(c => c.Header));
        Assert.Same(vm.SetPageTypeStoryCommand, pageType.Children[0].Command);
        Assert.Same(thumbnail, pageType.Children[0].CommandParameter);
    }

    [Fact]
    public void Build_Thumbnail_RotateSubmenuHasFourOptions()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);
        var thumbnail = MakeThumbnail();

        var entries = builder.Build(thumbnail);
        var rotate = entries![1];

        Assert.NotNull(rotate.Children);
        Assert.Equal(new[] { "No rotation", "90°", "180°", "270°" }, rotate.Children!.Select(c => c.Header));
        Assert.Same(vm.SetPageRotation90Command, rotate.Children[1].Command);
    }

    [Fact]
    public void Build_UnrecognizedTarget_ReturnsSavePageAsEntries()
    {
        var vm = new ReaderScreenViewModel(goBack: () => { });
        var builder = new ReaderPageContextMenuBuilder(vm);

        foreach (var entries in new[] { builder.Build(new object()), builder.Build(null) })
        {
            Assert.NotNull(entries);
            Assert.Equal(
                new[] { "Toggle bookmark", "Copy Page", "Set as issue cover", "Add Note…", "Clip a Region…", "Pin this page as a reference", "Save Page as PNG…", "Save Page as JPEG…", "Auto-crop this page", "Report Bad Page…" },
                entries!.Select(e => e.Header).ToArray());
            Assert.Same(vm.ToggleBookmarkCommand, entries[0].Command);
            Assert.Same(vm.CopyPageCommand, entries[1].Command);
            Assert.Same(vm.SetCurrentPageAsIssueCoverCommand, entries[2].Command);
            Assert.Same(vm.NoteOnThisPageCommand, entries[3].Command);
            Assert.Same(vm.ToggleClipModeCommand, entries[4].Command);
            Assert.Same(vm.PinCurrentPageCommand, entries[5].Command);
            Assert.Same(vm.SavePageAsPngCommand, entries[6].Command);
            Assert.Same(vm.SavePageAsJpegCommand, entries[7].Command);
            Assert.Same(vm.ReportBadPageCommand, entries[9].Command);
            Assert.Equal(new[] { "Bookmark", "Copy", "Clip", "Pin" }, entries.Where(e => e.QuickLabel is not null).Select(e => e.QuickLabel));
        }
    }
}
