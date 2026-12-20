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
    public const string ToggleBookmark = "Reader.ToggleBookmark";
    public const string AllPages = "Reader.AllPages";
    public const string ReaderSettings = "Reader.Settings";
    public const string ShortcutList = "Reader.ShortcutList";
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
    public const string EventsNew = "Continuity.New";
    public const string EventsAddIssues = "Continuity.AddIssues";
    public const string EventsShowAll = "Continuity.ShowAll";
    public const string EventsReview = "Continuity.Review";
    public const string EventsPrevious = "Continuity.Previous";
    public const string EventsNext = "Continuity.Next";
    public const string EventsReadingOrderTab = "Continuity.ReadingOrderTab";
    public const string EventsMapTab = "Continuity.MapTab";
    public const string EventsTimelineTab = "Continuity.TimelineTab";
    public const string EventsRead = "Continuity.Read";
    public const string EventsSelect = "Continuity.Select";
    public const string EventsMarkRead = "Continuity.MarkRead";
    public const string EventsReplay = "Continuity.Replay";
    public const string EventsMaximize = "Continuity.Maximize";
    public const string EventsRename = "Continuity.Rename";
    public const string EventsMoveEarlier = "Continuity.MoveEarlier";
    public const string EventsMoveLater = "Continuity.MoveLater";
    public const string EventsHelp = "Continuity.Help";

    public const string PanHorizontal = "Reader.PanHorizontal";
    public const string PanVertical = "Reader.PanVertical";
    public const string ZoomAxis = "Reader.ZoomAxis";

    public const string ToggleSidebar = "App.ToggleSidebar";
    public const string OpenSettings = "App.OpenSettings";

    public const string CloseCurrentView = "App.CloseCurrentView";

    public const string FocusSearch = "App.FocusSearch";
    public const string OpenQuickOpen = "App.OpenQuickOpen";
    public const string OpenShortcutSheet = "App.OpenShortcutSheet";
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
    public const string BooksTogglePreview = "Books.TogglePreview";

    public const string CastContinue = "Cast.Continue";
    public const string CastFlip = "Cast.Flip";
    public const string CastPin = "Cast.Pin";
    public const string CastEdit = "Cast.Edit";
    public const string CastUnreadOnly = "Cast.UnreadOnly";
    public const string CastNext = "Cast.Next";
    public const string CastPrevious = "Cast.Previous";
    public const string CastOpenIndex = "Cast.OpenIndex";
    public const string CastWant = "Cast.Want";
    public const string WantedRequest = "Wanted.Request";
    public const string WantedFollow = "Wanted.Follow";
    public const string WantedHide = "Wanted.Hide";
    public const string WantedTabPrevious = "Wanted.TabPrevious";
    public const string WantedTabNext = "Wanted.TabNext";
    public const string CastTab1 = "Cast.Tab1";
    public const string CastTab2 = "Cast.Tab2";
    public const string CastTab3 = "Cast.Tab3";
    public const string CastTab4 = "Cast.Tab4";
    public const string CastTab5 = "Cast.Tab5";
    public const string CastTab6 = "Cast.Tab6";

    public const string DetailContinue = "Detail.Continue";

    public const string DetailBack = "Detail.Back";
    public const string DetailEdit = "Detail.Edit";
    public const string DetailRead = "Detail.Read";
    public const string DetailToggleRead = "Detail.ToggleRead";
    public const string DetailSelect = "Detail.Select";
    public const string DetailNextView = "Detail.NextView";
    public const string DetailTab1 = "Detail.Tab1";
    public const string DetailTab2 = "Detail.Tab2";
    public const string DetailTab3 = "Detail.Tab3";
    public const string DetailTab4 = "Detail.Tab4";
    public const string DetailTab5 = "Detail.Tab5";
    public const string DetailTab6 = "Detail.Tab6";
    public const string DetailTab7 = "Detail.Tab7";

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
    public const string SmartNew = "SmartLists.New";
    public const string SmartEditRules = "SmartLists.EditRules";
    public const string SmartAllLists = "SmartLists.AllLists";
    public const string SmartPrevList = "SmartLists.PrevList";
    public const string SmartNextList = "SmartLists.NextList";
    public const string SmartRename = "SmartLists.Rename";
    public const string SmartRead = "SmartLists.Read";
    public const string ReadingEditOrder = "ReadingLists.EditOrder";
    public const string ReadingAddIssues = "ReadingLists.AddIssues";
    public const string ReadingToggleView = "ReadingLists.ToggleView";
    public const string ReadingJumpNext = "ReadingLists.JumpToNext";
    public const string ReadingPrevList = "ReadingLists.PreviousList";
    public const string ReadingNextList = "ReadingLists.NextList";
    public const string ReadingRename = "ReadingLists.Rename";
    public const string SmartSelect = "SmartLists.Select";
    public const string SmartMarkRead = "SmartLists.MarkRead";
    public const string SmartTheme = "SmartLists.Theme";
    public const string SmartHelp = "SmartLists.Help";
    public const string InsightsToday = "Insights.Today";
    public const string InsightsTrends = "Insights.Trends";
    public const string InsightsHistory = "Insights.History";
    public const string InsightsRecap = "Insights.Recap";
    public const string InsightsPreviousSection = "Insights.PreviousSection";
    public const string InsightsNextSection = "Insights.NextSection";
    public const string InsightsAddGoal = "Insights.AddGoal";
    public const string InsightsSearchHistory = "Insights.SearchHistory";
    public const string InsightsCommandBox = "Insights.CommandBox";
    public const string HomeCommandBox = "Home.CommandBox";
    public const string HomeNotToday = "Home.NotToday";
    public const string HomeOpenDetails = "Home.OpenDetails";
    public const string HomeCustomize = "Home.Customize";
    public const string HomeHelp = "Home.Help";
    public const string LibraryCommandBox = "Library.CommandBox";
    public const string LibrarySurprise = "Library.Surprise";
    public const string LibraryPeek = "Library.Peek";
    public const string LibraryReadFocused = "Library.ReadFocused";
    public const string LibraryMarkFocusedRead = "Library.MarkFocusedRead";
    public const string LibrarySelectFocused = "Library.SelectFocused";
    public const string LibraryToggleStage = "Library.ToggleStage";
    public const string LibraryCoverSize = "Library.CoverSize";
    public const string LibraryNewsprint = "Library.Newsprint";
    public const string LibraryShortcutSheet = "Library.ShortcutSheet";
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
