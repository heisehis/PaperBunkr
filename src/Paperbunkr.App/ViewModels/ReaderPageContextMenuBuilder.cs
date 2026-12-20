using System.Collections.Generic;
using FluentIcons.Common;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public sealed class ReaderPageContextMenuBuilder
{
    private readonly ReaderScreenViewModel _vm;

    public ReaderPageContextMenuBuilder(ReaderScreenViewModel vm) => _vm = vm;

    public IReadOnlyList<ContextMenuEntry>? Build(object? target) => target switch
    {
        ReaderThumbnailSample thumbnail => _vm.HasPageOverrides ? BuildForThumbnail(thumbnail) : null,
        _ => BuildForMainPage(),
    };

    private IReadOnlyList<ContextMenuEntry> BuildForMainPage()
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item("Copy Page", _vm.CopyPageCommand, icon: Symbol.Copy, inputGesture: "Ctrl+C", quickLabel: "Copy"),
        };

        if (_vm.HasAnnotations)
        {
            entries.Insert(0, ContextMenuEntry.Item("Toggle bookmark", _vm.ToggleBookmarkCommand, icon: Symbol.Bookmark, quickLabel: "Bookmark"));
        }

        if (_vm.HasPageOverrides)
        {
            entries.Add(ContextMenuEntry.Item("Set as issue cover", _vm.SetCurrentPageAsIssueCoverCommand, icon: Symbol.Image));
        }

        if (_vm.IsSpreadShowing)
        {
            entries.Add(ContextMenuEntry.Item("Copy Spread", _vm.CopySpreadCommand, icon: Symbol.Copy));
        }

        if (_vm.HasAnnotations)
        {
            entries.Add(ContextMenuEntry.Item("Add Note…", _vm.NoteOnThisPageCommand, icon: Symbol.Note));
        }

        if (_vm.HasAnnotations && !_vm.IsContinuousMode && !_vm.IsSpreadShowing)
        {
            entries.Add(ContextMenuEntry.Item("Clip a Region…", _vm.ToggleClipModeCommand, icon: Symbol.Crop, quickLabel: "Clip"));
        }

        entries.Add(_vm.HasPin
            ? ContextMenuEntry.Item("Unpin reference page", _vm.UnpinPageCommand, icon: Symbol.Pin, quickLabel: "Unpin")
            : ContextMenuEntry.Item("Pin this page as a reference", _vm.PinCurrentPageCommand, icon: Symbol.Pin, quickLabel: "Pin"));
        entries.Add(ContextMenuEntry.Item("Save Page as PNG…", _vm.SavePageAsPngCommand, icon: Symbol.Save));
        entries.Add(ContextMenuEntry.Item("Save Page as JPEG…", _vm.SavePageAsJpegCommand, icon: Symbol.Save));
        if (_vm.IsSpreadShowing)
        {
            entries.Add(ContextMenuEntry.Item("Save Spread as PNG…", _vm.SaveSpreadAsPngCommand, icon: Symbol.Save));
            entries.Add(ContextMenuEntry.Item("Save Spread as JPEG…", _vm.SaveSpreadAsJpegCommand, icon: Symbol.Save));
        }

        var cropMenu = ContextMenuEntry.SubMenu("Auto-crop this page", new[]
        {
            ContextMenuEntry.Item("Follow the setting", _vm.SetCurrentPageCropAutoCommand),
            ContextMenuEntry.Item("Never crop", _vm.SetCurrentPageCropNeverCommand),
            ContextMenuEntry.Item("Always crop", _vm.SetCurrentPageCropAlwaysCommand),
        }, icon: Symbol.Crop, isVisible: !_vm.IsContinuousMode);
        if (cropMenu is not null)
        {
            entries.Add(cropMenu);
        }

        entries.Add(ContextMenuEntry.Item("Report Bad Page…", _vm.ReportBadPageCommand, icon: Symbol.Flag));
        return entries;
    }

    private IReadOnlyList<ContextMenuEntry> BuildForThumbnail(ReaderThumbnailSample thumbnail)
    {
        var entries = new List<ContextMenuEntry>
        {
            ContextMenuEntry.SubMenu("Page Type", new[]
            {
                ContextMenuEntry.Item("Story", _vm.SetPageTypeStoryCommand, thumbnail),
                ContextMenuEntry.Item("Cover", _vm.SetPageTypeCoverCommand, thumbnail),
                ContextMenuEntry.Item("Advertisement", _vm.SetPageTypeAdvertisementCommand, thumbnail),
                ContextMenuEntry.Item("Deleted", _vm.SetPageTypeDeletedCommand, thumbnail),
            })!,
            ContextMenuEntry.SubMenu("Rotate", new[]
            {
                ContextMenuEntry.Item("No rotation", _vm.SetPageRotation0Command, thumbnail),
                ContextMenuEntry.Item("90°", _vm.SetPageRotation90Command, thumbnail),
                ContextMenuEntry.Item("180°", _vm.SetPageRotation180Command, thumbnail),
                ContextMenuEntry.Item("270°", _vm.SetPageRotation270Command, thumbnail),
            })!,
        };

        var spreadMenu = ContextMenuEntry.SubMenu("Spread position", new[]
        {
            ContextMenuEntry.Item("Automatic", _vm.SetSpreadPositionDefaultCommand, thumbnail),
            ContextMenuEntry.Item("Near side (leading)", _vm.SetSpreadPositionNearCommand, thumbnail),
            ContextMenuEntry.Item("Far side (trailing)", _vm.SetSpreadPositionFarCommand, thumbnail),
        }, isVisible: !_vm.IsContinuousMode);
        if (spreadMenu is not null)
        {
            entries.Add(spreadMenu);
        }

        entries.Add(ContextMenuEntry.Item("Report Bad Page…", _vm.ReportBadPageCommand, thumbnail));

        return entries;
    }
}
