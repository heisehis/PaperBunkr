using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class MangaDetailContextMenuBuilder
{
    private readonly MangaDetailScreenViewModel _vm;

    public MangaDetailContextMenuBuilder(MangaDetailScreenViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        ChapterRowSample row => BuildChapterMenu(row),
        _ => null,
    };

    private IReadOnlyList<ContextMenuEntry> BuildChapterMenu(ChapterRowSample row) => new[]
    {
        ContextMenuEntry.Item("Edit Chapter Details", _vm.EditChapterPropertiesCommand, row),
        ContextMenuEntry.Item("Edit Series…", _vm.EditSeriesCommand),
        ContextMenuEntry.Item("Show in Explorer", _vm.RevealChapterCommand, row),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Mark as Read", _vm.MarkChapterReadCommand, row),
        ContextMenuEntry.Item("Mark as Unread", _vm.MarkChapterUnreadCommand, row),
        ContextMenuEntry.Separator,
        ContextMenuEntry.Item("Set Cover…", _vm.ChangeChapterCoverCommand, row),
        ContextMenuEntry.Item("Reset Cover", _vm.ResetChapterCoverCommand, row),
    };
}
