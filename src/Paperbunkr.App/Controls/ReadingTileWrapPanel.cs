using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Controls;

public sealed class ReadingTileWrapPanel : Panel
{
    public const double HeadingHeight = 44;

    public double FolderHeadingY { get; private set; } = -1;

    public double ListHeadingY { get; private set; }

    public event EventHandler? HeadingsChanged;

    private readonly record struct Placement(Control Child, Rect Bounds);

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = AvailableWidth(availableSize.Width);
        foreach (var child in Children)
        {
            if (child.IsVisible)
            {
                child.Measure(new Size(Cell(child, width), double.PositiveInfinity));
            }
        }

        return new Size(width, Place(width, out _));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double width = AvailableWidth(finalSize.Width);
        double folderBefore = FolderHeadingY, listBefore = ListHeadingY;
        Place(width, out var placements);
        foreach (var placement in placements)
        {
            placement.Child.Arrange(placement.Bounds);
        }

        if (folderBefore != FolderHeadingY || listBefore != ListHeadingY)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => HeadingsChanged?.Invoke(this, EventArgs.Empty));
        }

        return new Size(width, finalSize.Height);
    }

    private static double AvailableWidth(double available) =>
        double.IsInfinity(available) || available <= 0 ? ReadingGalleryView.MinCardWidth + ReadingGalleryView.CardGap : available;

    private static bool IsFolder(Control child) => child.DataContext is ReadingGalleryTile { IsFolder: true };

    private static double Cell(Control child, double width) =>
        IsFolder(child) ? ReadingGalleryView.FolderLayout(width).Cell : ReadingGalleryView.Layout(width).Cell;

    private double Place(double width, out List<Placement> placements)
    {
        placements = new List<Placement>();
        double x = 0, y = 0, rowHeight = 0;
        bool? previousFolder = null;
        double folderY = -1, listY = -1;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            bool folder = IsFolder(child);
            double cell = Cell(child, width);
            if (previousFolder is { } was && (was != folder || x + cell > width + 0.5))
            {
                y += rowHeight;
                x = 0;
                rowHeight = 0;
            }

            if (previousFolder != folder)
            {
                if (folder)
                {
                    folderY = y;
                }
                else
                {
                    listY = y;
                }

                y += HeadingHeight;
            }

            placements.Add(new Placement(child, new Rect(x, y, cell, child.DesiredSize.Height)));
            x += cell;
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            previousFolder = folder;
        }

        double total = y + rowHeight;
        if (listY < 0)
        {
            listY = total;
            total += HeadingHeight;
        }

        FolderHeadingY = folderY;
        ListHeadingY = listY;
        return total;
    }
}
