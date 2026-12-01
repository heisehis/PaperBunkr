using System;

namespace Paperbunkr.App.Views;

internal static class ReadingGalleryNavigation
{
    public static (int? Target, bool Leaves) Vertical(bool down, int index, int folders, int total, int folderColumns, int listColumns)
    {
        folderColumns = Math.Max(1, folderColumns);
        listColumns = Math.Max(1, listColumns);
        int lists = total - folders;

        if (index < folders)
        {
            int row = index / folderColumns, column = index % folderColumns;
            if (!down)
            {
                return row == 0 ? (null, true) : (index - folderColumns, false);
            }

            if (index + folderColumns < folders)
            {
                return (index + folderColumns, false);
            }

            if (row < (folders - 1) / folderColumns)
            {
                return (folders - 1, false);
            }

            return lists == 0 ? (null, false) : (folders + Math.Min(lists - 1, Math.Min(listColumns - 1, column * listColumns / folderColumns)), false);
        }

        int listIndex = index - folders;
        int listRow = listIndex / listColumns, listColumn = listIndex % listColumns;
        if (down)
        {
            if (listIndex + listColumns < lists)
            {
                return (index + listColumns, false);
            }

            return listRow < (lists - 1) / listColumns ? (total - 1, false) : (null, false);
        }

        if (listRow > 0)
        {
            return (index - listColumns, false);
        }

        if (folders == 0)
        {
            return (null, true);
        }

        int lastFolderRow = (folders - 1) / folderColumns * folderColumns;
        return (Math.Min(folders - 1, lastFolderRow + Math.Min(folderColumns - 1, listColumn * folderColumns / listColumns)), false);
    }

    public static bool IsFirstColumn(int index, int folders, int folderColumns, int listColumns) =>
        index < folders ? index % Math.Max(1, folderColumns) == 0 : (index - folders) % Math.Max(1, listColumns) == 0;
}
