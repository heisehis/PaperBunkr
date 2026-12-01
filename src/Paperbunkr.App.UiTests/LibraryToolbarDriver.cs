using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;

namespace Paperbunkr.App.UiTests;

internal static class LibraryToolbarDriver
{
    private static readonly TimeSpan FindTimeout = TimeSpan.FromSeconds(8);

    public static AutomationElement Find(Window window, string id) =>
        Retry.WhileNull(
            () => window.FindFirstDescendant(cf => cf.ByAutomationId(id)),
            FindTimeout, throwOnTimeout: true,
            timeoutMessage: $"No element with AutomationId '{id}' appeared within {FindTimeout}.").Result!;

    public static AutomationElement? TryFind(Window window, string id) =>
        window.FindFirstDescendant(cf => cf.ByAutomationId(id));

    public static void Invoke(Window window, string id) => Find(window, id).AsButton().Invoke();

    public static void GoToLibrary(Window window)
    {
        Invoke(window, "LibraryRailButton");
        Find(window, "LibraryDisplayButton");
    }

    public static void SelectViewMode(Window window, string switchId) => Invoke(window, switchId);

    private static void SelectFromChip(Window window, string chipId, string optionId)
    {
        if (TryFind(window, optionId) is null)
        {
            Invoke(window, chipId);
        }

        Invoke(window, optionId);
    }

    public static void SelectSort(Window window, string optionId) => SelectFromChip(window, "LibrarySortChip", optionId);

    public static void SelectGroup(Window window, string optionId) => SelectFromChip(window, "LibraryGroupChip", optionId);

    public static string SortChipText(Window window) => Find(window, "LibrarySortChip").Name;

    public static string GroupChipText(Window window) => Find(window, "LibraryGroupChip").Name;

    public static string DisplayButtonName(Window window) => Find(window, "LibraryDisplayButton").Name;

    public static string WorkspaceButtonName(Window window) => Find(window, "LibraryWorkspaceButton").Name;

    public static void ApplyWorkspace(Window window, string name)
    {
        string rowId = $"LibraryWorkspaceRow_{name}";
        if (TryFind(window, rowId) is null)
        {
            Invoke(window, "LibraryWorkspaceButton");
        }

        Invoke(window, rowId);
    }
}
