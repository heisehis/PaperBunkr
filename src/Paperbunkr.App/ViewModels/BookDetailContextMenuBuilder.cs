using FluentIcons.Common;
using System.Collections.Generic;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class BookDetailContextMenuBuilder
{
    private readonly BookDetailScreenViewModel _vm;

    public BookDetailContextMenuBuilder(BookDetailScreenViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        BookBookmarkSummary bookmark => new[]
        {
            ContextMenuEntry.Item("Delete Bookmark", _vm.DeleteBookmarkCommand, bookmark, Symbol.Delete, isDanger: true),
        },
        BookCardSample card => new[]
        {
            ContextMenuEntry.Item("Edit…", _vm.EditBookInSeriesCommand, card, Symbol.Edit),
        },
        _ => null,
    };
}
