using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public readonly record struct InputAction
{
    public InputAction(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    public string Id { get; }

    public bool IsDefined => Id is not null;

    public static implicit operator InputAction(string id) => new(id);

    public override string ToString() => Id ?? string.Empty;
}

public static class InputActionIds
{
    public const string PageTurnLeft = "Reader.PageTurnLeft";

    public const string PageTurnRight = "Reader.PageTurnRight";

    public const string PageTurnUp = "Reader.PageTurnUp";

    public const string PageTurnDown = "Reader.PageTurnDown";

    public const string NextPage = "Reader.NextPage";

    public const string PreviousPage = "Reader.PreviousPage";

    public const string FirstPage = "Reader.FirstPage";
    public const string LastPage = "Reader.LastPage";
    public const string GoToPage = "Reader.GoToPage";

    public const string PanLeft = "Reader.PanLeft";
    public const string PanRight = "Reader.PanRight";
    public const string PanUp = "Reader.PanUp";
    public const string PanDown = "Reader.PanDown";

    public const string ScrollLeft = "Reader.ScrollLeft";
    public const string ScrollRight = "Reader.ScrollRight";
    public const string ScrollUp = "Reader.ScrollUp";
    public const string ScrollDown = "Reader.ScrollDown";
    public const string ScrollPageUp = "Reader.ScrollPageUp";
    public const string ScrollPageDown = "Reader.ScrollPageDown";
    public const string ScrollToStart = "Reader.ScrollToStart";
    public const string ScrollToEnd = "Reader.ScrollToEnd";
    public const string ToggleAutoScroll = "Reader.ToggleAutoScroll";

    public const string PreviousBookmark = "Reader.PreviousBookmark";
    public const string NextBookmark = "Reader.NextBookmark";

    public const string JumpBack = "Reader.JumpBack";

    public const string LeaveReader = "Reader.Leave";

    public const string ZoomIn = "Reader.ZoomIn";
    public const string ZoomOut = "Reader.ZoomOut";
    public const string ResetZoom = "Reader.ResetZoom";

    public const string FitOriginal = "Reader.FitOriginal";
    public const string FitAll = "Reader.FitAll";
    public const string FitWidth = "Reader.FitWidth";
    public const string FitHeight = "Reader.FitHeight";
    public const string FitBest = "Reader.FitBest";

    public const string RotateClockwise = "Reader.RotateClockwise";
    public const string RotateCounterClockwise = "Reader.RotateCounterClockwise";
    public const string ToggleDoublePageMode = "Reader.ToggleDoublePageMode";

    public const string ToggleReadingDirection = "Reader.ToggleReadingDirection";

    public const string ToggleGuidedView = "Reader.ToggleGuidedView";

    public const string CommandPalette = "Reader.CommandPalette";
    public const string ToggleInfoPanel = "Reader.ToggleInfoPanel";
    public const string PinPage = "Reader.PinPage";
    public const string ClipRegion = "Reader.ClipRegion";
    public const string CopyPage = "Reader.CopyPage";
    public const string ReportBadPage = "Reader.ReportBadPage";
    public const string NextProfile = "Reader.NextProfile";
    public const string ToggleSessionHud = "Reader.ToggleSessionHud";
    public const string ToggleWarmShift = "Reader.ToggleWarmShift";

    public const string ToggleChrome = "Reader.ToggleChrome";

    public const string TogglePerfOverlay = "Reader.TogglePerfOverlay";

    public const string ToggleFullscreen = "Reader.ToggleFullscreen";
    public const string ContinuityToggleMapMaximize = "Continuity.ToggleMapMaximize";
    public const string ContinuityMapZoomIn = "Continuity.MapZoomIn";
    public const string ContinuityMapZoomOut = "Continuity.MapZoomOut";

    public const string PanHorizontal = "Reader.PanHorizontal";
    public const string PanVertical = "Reader.PanVertical";
    public const string ZoomAxis = "Reader.ZoomAxis";

    public const string ToggleSidebar = "App.ToggleSidebar";
    public const string OpenSettings = "App.OpenSettings";

    public const string CloseCurrentView = "App.CloseCurrentView";

    public const string FocusSearch = "App.FocusSearch";
    public const string OpenQuickOpen = "App.OpenQuickOpen";
    public const string Undo = "App.Undo";
    public const string Redo = "App.Redo";
    public const string Quit = "App.Quit";
    public const string CycleScreenForward = "App.CycleScreenForward";
    public const string CycleScreenBackward = "App.CycleScreenBackward";
    public const string ToggleLibraryPreview = "App.ToggleLibraryPreview";

    public const string ListOptions = "App.ListOptions";
    public const string SaveListLayout = "App.SaveListLayout";
    public const string EditListLayouts = "App.EditListLayouts";

    public const string FocusUp = "App.FocusUp";

    public const string FocusDown = "App.FocusDown";
    public const string FocusLeft = "App.FocusLeft";
    public const string FocusRight = "App.FocusRight";

    public const string Activate = "App.Activate";

    public const string ToggleSelect = "App.ToggleSelect";

    public const string RenameItem = "App.RenameItem";

    public const string DeleteItem = "App.DeleteItem";

    public const string ContextMenu = "App.ContextMenu";

    public const string TabPrevious = "App.TabPrevious";

    public const string TabNext = "App.TabNext";

    public const string ScrollVertical = "App.ScrollVertical";

    public const string FocusFirst = "App.FocusFirst";

    public const string FocusLast = "App.FocusLast";

    public const string ItemPageUp = "App.ItemPageUp";

    public const string ItemPageDown = "App.ItemPageDown";

    public const string ScrollHorizontal = "App.ScrollHorizontal";

    public const string BookNextPage = "BookReader.NextPage";
    public const string BookPreviousPage = "BookReader.PreviousPage";

    public const string BookAnnouncePosition = "BookReader.AnnouncePosition";

    public const string BookJumpBack = "BookReader.JumpBack";

    public const string BookLookUp = "BookReader.LookUp";

    public const string BookSpeakToggle = "BookReader.SpeakToggle";
    public const string BookSpeakPause = "BookReader.SpeakPause";
    public const string BookSpeakFaster = "BookReader.SpeakFaster";
    public const string BookSpeakSlower = "BookReader.SpeakSlower";

    public const string BookRulerToggle = "BookReader.RulerToggle";
    public const string BookRulerLineUp = "BookReader.RulerLineUp";
    public const string BookRulerLineDown = "BookReader.RulerLineDown";
    public const string BookAutoScrollToggle = "BookReader.AutoScrollToggle";
    public const string BookAutoScrollFaster = "BookReader.AutoScrollFaster";
    public const string BookAutoScrollSlower = "BookReader.AutoScrollSlower";

    public const string CompareNextPage = "Compare.NextPage";
    public const string ComparePreviousPage = "Compare.PreviousPage";
    public const string CompareFirstPage = "Compare.FirstPage";
    public const string CompareFlip = "Compare.Flip";
    public const string CompareToggleMode = "Compare.ToggleMode";
    public const string CompareResetView = "Compare.ResetView";
    public const string CompareKeepA = "Compare.KeepA";
    public const string CompareKeepB = "Compare.KeepB";

    public const string ScrapeMatchNext = "ScrapeMatch.Next";
    public const string ScrapeMatchPrevious = "ScrapeMatch.Previous";
    public const string ScrapeMatchExpand = "ScrapeMatch.Expand";
    public const string ScrapeMatchCollapse = "ScrapeMatch.Collapse";
    public const string ScrapeMatchAccept = "ScrapeMatch.Accept";

    public const string NavigateBack = "App.NavigateBack";
    public const string NavigateForward = "App.NavigateForward";

    public const string Refresh = "App.Refresh";

    public const string NewItem = "App.NewItem";

    public const string Save = "App.Save";

    public const string BooksEditSelection = "Books.EditSelection";
    public const string BooksDeleteSelection = "Books.DeleteSelection";
    public const string BooksSelectAll = "Books.SelectAll";

    public const string DetailContinue = "Detail.Continue";

    public const string DetailBack = "Detail.Back";
    public const string DetailEdit = "Detail.Edit";

    public const string SmartDuplicate = "SmartLists.Duplicate";

    public const string LibraryEdit = "Library.Edit";
    public const string LibraryRate0 = "Library.Rate0";
    public const string LibraryRate1 = "Library.Rate1";
    public const string LibraryRate2 = "Library.Rate2";
    public const string LibraryRate3 = "Library.Rate3";
    public const string LibraryRate4 = "Library.Rate4";
    public const string LibraryRate5 = "Library.Rate5";
    public const string LibraryMarkRead = "Library.MarkRead";
    public const string LibraryMarkUnread = "Library.MarkUnread";
    public const string LibraryReveal = "Library.Reveal";
    public const string LibraryCopyData = "Library.CopyData";
    public const string LibraryPasteData = "Library.PasteData";
    public const string LibraryCopyPaths = "Library.CopyPaths";
    public const string LibrarySelectAll = "Library.SelectAll";
    public const string LibraryDeleteSelection = "Library.DeleteSelection";
}

public enum InputActionKind
{
    Button,
    Axis,
}

public sealed record InputActionInfo(
    InputAction Action,
    string Group,
    string Label,
    InputScope Scope,
    InputContext Context,
    IReadOnlyList<InputBinding> Defaults,
    InputActionKind Kind = InputActionKind.Button,
    bool FiresInTextInput = false,
    IReadOnlyList<string>? FormerIds = null,
    Key? CanonicalKey = null)
{
    public string Id => Action.Id;
}

public interface IInputActionCatalog
{
    IReadOnlyList<InputActionInfo> All { get; }

    InputActionInfo? Find(InputAction action);

    void Register(InputActionInfo info);

    bool Unregister(string id);
}
