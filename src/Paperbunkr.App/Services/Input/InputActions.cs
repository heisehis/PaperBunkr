using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace Paperbunkr.App.Services.Input;

public static class InputActions
{
    public const string NavigationGroup = "Navigation";
    public const string ZoomFitGroup = "Zoom & Fit";
    public const string DisplayGroup = "Display";
    public const string GeneralGroup = "General";
    public const string LibraryGroup = "Library";
    public const string GamepadGroup = "Gamepad";
    public const string BookReaderGroup = "Book reader";
    public const string CompareGroup = "Compare";
    public const string ScraperGroup = "Scraper";
    public const string AllScreensGroup = "All screens";
    public const string BooksGroup = "Books";
    public const string SmartListsGroup = "Smart lists";
    public const string ReadingListsGroup = "Reading lists";
    public const string DetailGroup = "Detail screens";
    public const string CastGroup = "Cast pages";
    public const string WantedGroup = "Wanted";
    public const string MapGroup = "Map";
    public const string EventsGroup = "Continuity";
    public const string InsightsGroup = "Insights";
    public const string HomeGroup = "Home";

    public static IReadOnlyList<InputActionInfo> Core { get; } = Build();

    private static InputBinding K(Key key, KeyModifiers modifiers = KeyModifiers.None) => InputBinding.ForKey(key, modifiers);

    private static InputBinding Wheel(WheelDirection direction, KeyModifiers modifiers = KeyModifiers.None) => InputBinding.ForWheel(direction, modifiers);

    private static InputBinding Mouse(MouseButton button) => InputBinding.ForMouseButton(button);

    private static InputBinding Pad(GamepadInput input) => InputBinding.ForPad(input);

    private static InputActionInfo Reader(string id, string group, string label, InputContext context, params InputBinding[] defaults) =>
        new(id, group, label, InputScope.Reader, context, defaults);

    private static InputActionInfo App(string id, string group, string label, InputScope scope, bool firesInTextInput, params InputBinding[] defaults) =>
        new(id, group, label, scope, InputContext.Always, defaults, FiresInTextInput: firesInTextInput);

    private static InputActionInfo Canon(string id, string label, Key canonical, params InputBinding[] extras) =>
        new(id, AllScreensGroup, label, InputScope.Global, InputContext.Always, [K(canonical), .. extras], CanonicalKey: canonical);

    private static IReadOnlyList<InputActionInfo> Build()
    {
        const KeyModifiers Ctrl = KeyModifiers.Control;
        const KeyModifiers Shift = KeyModifiers.Shift;
        const KeyModifiers Alt = KeyModifiers.Alt;
        const InputContext Always = InputContext.Always;
        const InputContext Paged = InputContext.Paged;
        const InputContext Unzoomed = InputContext.PagedUnzoomed;
        const InputContext Zoomed = InputContext.PagedZoomed;
        const InputContext Continuous = InputContext.Continuous;

        return new List<InputActionInfo>
        {
            App(InputActionIds.InsightsToday, InsightsGroup, "Today tab", InputScope.Insights, false, K(Key.D1)),
            App(InputActionIds.InsightsTrends, InsightsGroup, "Trends tab", InputScope.Insights, false, K(Key.D2)),
            App(InputActionIds.InsightsHistory, InsightsGroup, "History tab", InputScope.Insights, false, K(Key.D3)),
            App(InputActionIds.InsightsRecap, InsightsGroup, "Recap tab", InputScope.Insights, false, K(Key.D4)),
            App(InputActionIds.InsightsPreviousSection, InsightsGroup, "Previous Trends section", InputScope.Insights, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.InsightsNextSection, InsightsGroup, "Next Trends section", InputScope.Insights, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.InsightsAddGoal, InsightsGroup, "Add a reading goal", InputScope.Insights, false, K(Key.G)),
            App(InputActionIds.InsightsSearchHistory, InsightsGroup, "Search history", InputScope.Insights, false, K(Key.OemQuestion)),
            App(InputActionIds.InsightsCommandBox, InsightsGroup, "Command box", InputScope.Insights, false, K(Key.K, Ctrl)),
            App(InputActionIds.HomeCommandBox, HomeGroup, "Command box", InputScope.Home, false, K(Key.K, Ctrl)),
            App(InputActionIds.HomeNotToday, HomeGroup, "Not today (put the open pick back until tomorrow)", InputScope.Home, false, K(Key.S)),
            App(InputActionIds.HomeOpenDetails, HomeGroup, "Open the open pick's details", InputScope.Home, false, K(Key.D)),
            App(InputActionIds.HomeCustomize, HomeGroup, "Customise Home", InputScope.Home, false, K(Key.C)),
            App(InputActionIds.HomeHelp, HomeGroup, "Home shortcuts", InputScope.Home, false, K(Key.OemQuestion, Shift)),
            App(InputActionIds.ContinuityToggleMapMaximize, MapGroup, "Maximize map", InputScope.Continuity, false, K(Key.F11)),
            App(InputActionIds.ContinuityMapZoomIn, MapGroup, "Zoom map in", InputScope.Continuity, false, Wheel(WheelDirection.Up, Ctrl)),
            App(InputActionIds.ContinuityMapZoomOut, MapGroup, "Zoom map out", InputScope.Continuity, false, Wheel(WheelDirection.Down, Ctrl)),
            App(InputActionIds.EventsNew, EventsGroup, "New event or continuity", InputScope.Continuity, false, K(Key.N)),
            App(InputActionIds.EventsAddIssues, EventsGroup, "Add issues or series", InputScope.Continuity, false, K(Key.E)),
            App(InputActionIds.EventsShowAll, EventsGroup, "Show everything", InputScope.Continuity, false, K(Key.L)),
            App(InputActionIds.EventsReview, EventsGroup, "Review suggestions", InputScope.Continuity, false, K(Key.I)),
            App(InputActionIds.EventsPrevious, EventsGroup, "Previous event or continuity", InputScope.Continuity, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.EventsNext, EventsGroup, "Next event or continuity", InputScope.Continuity, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.EventsReadingOrderTab, EventsGroup, "First tab", InputScope.Continuity, false, K(Key.D1)),
            App(InputActionIds.EventsMapTab, EventsGroup, "Second tab", InputScope.Continuity, false, K(Key.D2)),
            App(InputActionIds.EventsTimelineTab, EventsGroup, "Third tab", InputScope.Continuity, false, K(Key.D3)),
            App(InputActionIds.EventsRead, EventsGroup, "Read next or the focused cover", InputScope.Continuity, false, K(Key.R)),
            App(InputActionIds.EventsSelect, EventsGroup, "Select the focused cover", InputScope.Continuity, false, K(Key.X)),
            App(InputActionIds.EventsMarkRead, EventsGroup, "Mark read", InputScope.Continuity, false, K(Key.M)),
            App(InputActionIds.EventsReplay, EventsGroup, "Replay the story", InputScope.Continuity, false, K(Key.P)),
            App(InputActionIds.EventsMaximize, EventsGroup, "Maximize the map (letter)", InputScope.Continuity, false, K(Key.F)),
            App(InputActionIds.EventsRename, EventsGroup, "Rename", InputScope.Continuity, false, K(Key.F2)),
            App(InputActionIds.EventsMoveEarlier, EventsGroup, "Move the issue earlier", InputScope.Continuity, false, K(Key.Left, Alt)),
            App(InputActionIds.EventsMoveLater, EventsGroup, "Move the issue later", InputScope.Continuity, false, K(Key.Right, Alt)),
            App(InputActionIds.EventsHelp, EventsGroup, "Show the shortcut sheet", InputScope.Continuity, false, K(Key.OemQuestion, Shift)),
            Reader(InputActionIds.PageTurnLeft, NavigationGroup, "Page back (spatial left)", Unzoomed, K(Key.Left), Pad(GamepadInput.DPadLeft), Pad(GamepadInput.LeftStickLeft)),
            Reader(InputActionIds.PageTurnRight, NavigationGroup, "Page forward (spatial right)", Unzoomed, K(Key.Right), Pad(GamepadInput.DPadRight), Pad(GamepadInput.LeftStickRight)),
            Reader(InputActionIds.PageTurnUp, NavigationGroup, "Page back (vertical paging)", Unzoomed, K(Key.Up), Pad(GamepadInput.DPadUp), Pad(GamepadInput.LeftStickUp)),
            Reader(InputActionIds.PageTurnDown, NavigationGroup, "Page forward (vertical paging)", Unzoomed, K(Key.Down), Pad(GamepadInput.DPadDown), Pad(GamepadInput.LeftStickDown)),
            Reader(
                InputActionIds.NextPage, NavigationGroup, "Next page (reading order)", Paged,
                K(Key.PageDown), K(Key.Space), K(Key.MediaNextTrack), Pad(GamepadInput.A), Pad(GamepadInput.RightShoulder), Mouse(MouseButton.XButton2)),
            Reader(
                InputActionIds.PreviousPage, NavigationGroup, "Previous page (reading order)", Paged,
                K(Key.PageUp), K(Key.Space, Shift), K(Key.MediaPreviousTrack), Pad(GamepadInput.B), Pad(GamepadInput.LeftShoulder), Mouse(MouseButton.XButton1)),
            Reader(InputActionIds.FirstPage, NavigationGroup, "First page", Paged, K(Key.Home)),
            Reader(InputActionIds.LastPage, NavigationGroup, "Last page", Paged, K(Key.End)),
            Reader(InputActionIds.GoToPage, NavigationGroup, "Go to page…", Always, K(Key.G, Ctrl)),

            Reader(InputActionIds.PanLeft, NavigationGroup, "Pan left (zoomed in)", Zoomed, K(Key.Left), Pad(GamepadInput.DPadLeft), Pad(GamepadInput.LeftStickLeft)),
            Reader(InputActionIds.PanRight, NavigationGroup, "Pan right (zoomed in)", Zoomed, K(Key.Right), Pad(GamepadInput.DPadRight), Pad(GamepadInput.LeftStickRight)),
            Reader(InputActionIds.PanUp, NavigationGroup, "Pan up (zoomed in)", Zoomed, K(Key.Up), Pad(GamepadInput.DPadUp), Pad(GamepadInput.LeftStickUp)),
            Reader(InputActionIds.PanDown, NavigationGroup, "Pan down (zoomed in)", Zoomed, K(Key.Down), Pad(GamepadInput.DPadDown), Pad(GamepadInput.LeftStickDown)),

            Reader(InputActionIds.ScrollLeft, NavigationGroup, "Scroll left (continuous)", Continuous, K(Key.Left), Pad(GamepadInput.DPadLeft), Pad(GamepadInput.LeftStickLeft)),
            Reader(InputActionIds.ScrollRight, NavigationGroup, "Scroll right (continuous)", Continuous, K(Key.Right), Pad(GamepadInput.DPadRight), Pad(GamepadInput.LeftStickRight)),
            Reader(InputActionIds.ScrollUp, NavigationGroup, "Scroll up (continuous)", Continuous, K(Key.Up), Pad(GamepadInput.DPadUp), Pad(GamepadInput.LeftStickUp)),
            Reader(InputActionIds.ScrollDown, NavigationGroup, "Scroll down (continuous)", Continuous, K(Key.Down), Pad(GamepadInput.DPadDown), Pad(GamepadInput.LeftStickDown)),
            Reader(
                InputActionIds.ScrollPageUp, NavigationGroup, "Scroll up a page (continuous)", Continuous,
                K(Key.PageUp), Pad(GamepadInput.B), Pad(GamepadInput.LeftShoulder), Mouse(MouseButton.XButton1)),
            Reader(
                InputActionIds.ScrollPageDown, NavigationGroup, "Scroll down a page (continuous)", Continuous,
                K(Key.PageDown), Pad(GamepadInput.A), Pad(GamepadInput.RightShoulder), Mouse(MouseButton.XButton2)),
            Reader(InputActionIds.ScrollToStart, NavigationGroup, "Scroll to start (continuous)", Continuous, K(Key.Home)),
            Reader(InputActionIds.ScrollToEnd, NavigationGroup, "Scroll to end (continuous)", Continuous, K(Key.End)),
            Reader(InputActionIds.ToggleAutoScroll, NavigationGroup, "Toggle auto-scroll (continuous)", Continuous, K(Key.S)),

            Reader(InputActionIds.PreviousBookmark, NavigationGroup, "Previous bookmark", Always, K(Key.PageUp, Ctrl)),
            Reader(InputActionIds.NextBookmark, NavigationGroup, "Next bookmark", Always, K(Key.PageDown, Ctrl)),
            Reader(InputActionIds.JumpBack, NavigationGroup, "Back to previous position (after a jump)", Always, K(Key.Left, Alt)),
            Reader(InputActionIds.LeaveReader, NavigationGroup, "Close the reader", Always, Pad(GamepadInput.Back)),
            Reader(InputActionIds.ReportBadPage, NavigationGroup, "Report a bad page", Always, K(Key.X)),
            Reader(InputActionIds.CommandPalette, NavigationGroup, "Reader command palette", Always, K(Key.K, Ctrl), Pad(GamepadInput.Start)),
            Reader(InputActionIds.ToggleBookmark, NavigationGroup, "Bookmark this page", Always, K(Key.B)),
            Reader(InputActionIds.AllPages, NavigationGroup, "All pages", Always, K(Key.T)),
            Reader(InputActionIds.ReaderSettings, DisplayGroup, "Reading settings", Paged, K(Key.S)),
            Reader(InputActionIds.ShortcutList, DisplayGroup, "List the keyboard shortcuts", Always, K(Key.OemQuestion, Shift)),

            Reader(InputActionIds.ZoomIn, ZoomFitGroup, "Zoom in", Always, K(Key.Z), Wheel(WheelDirection.Up, Ctrl)),
            Reader(InputActionIds.ZoomOut, ZoomFitGroup, "Zoom out", Always, K(Key.Z, Shift), Wheel(WheelDirection.Down, Ctrl)),
            Reader(InputActionIds.ResetZoom, ZoomFitGroup, "Reset zoom", Always),
            Reader(InputActionIds.FitOriginal, ZoomFitGroup, "Fit: Original size", Always, K(Key.D1)),
            Reader(InputActionIds.FitAll, ZoomFitGroup, "Fit: Fit all", Always, K(Key.D2)),
            Reader(InputActionIds.FitWidth, ZoomFitGroup, "Fit: Fit width", Always, K(Key.D3)),
            Reader(InputActionIds.FitHeight, ZoomFitGroup, "Fit: Fit height", Always, K(Key.D4)),
            Reader(InputActionIds.FitBest, ZoomFitGroup, "Fit: Best fit", Always, K(Key.D5)),
            Reader(InputActionIds.RotateClockwise, DisplayGroup, "Rotate clockwise", Always, K(Key.R)),
            Reader(InputActionIds.RotateCounterClockwise, DisplayGroup, "Rotate counter-clockwise", Always, K(Key.R, Shift)),
            Reader(InputActionIds.ToggleDoublePageMode, DisplayGroup, "Toggle double-page mode", Always),
            Reader(InputActionIds.ToggleReadingDirection, DisplayGroup, "Toggle reading direction (LTR/RTL)", Always),
            Reader(InputActionIds.ToggleGuidedView, DisplayGroup, "Toggle guided panel view", Paged, K(Key.G)),

            Reader(InputActionIds.ToggleInfoPanel, DisplayGroup, "Toggle info panel", Always, K(Key.I)),
            Reader(InputActionIds.PinPage, DisplayGroup, "Pin this page as a reference", Always, K(Key.P, Shift)),
            Reader(InputActionIds.ClipRegion, DisplayGroup, "Clip a region of this page", Paged, K(Key.C, Ctrl | Shift)),
            Reader(InputActionIds.CopyPage, DisplayGroup, "Copy page (or spread) to the clipboard", Always, K(Key.C, Ctrl)),
            Reader(InputActionIds.NextProfile, DisplayGroup, "Next reader profile", Always, K(Key.P)),
            Reader(InputActionIds.ToggleSessionHud, DisplayGroup, "Toggle reading stats", Always, K(Key.H)),
            Reader(InputActionIds.ToggleWarmShift, DisplayGroup, "Toggle warm tint", Always, K(Key.W)),
            Reader(InputActionIds.ToggleChrome, DisplayGroup, "Show or hide the toolbar", Always, Pad(GamepadInput.Y)),
            Reader(InputActionIds.TogglePerfOverlay, DisplayGroup, "Toggle the performance overlay", Always, K(Key.P, Ctrl | Shift)),

            Reader(InputActionIds.ToggleFullscreen, DisplayGroup, "Toggle fullscreen", Always, K(Key.F), K(Key.F11), Pad(GamepadInput.X)),

            new(InputActionIds.PanHorizontal, GamepadGroup, "Pan / scroll horizontally (right stick)", InputScope.Reader, Always, [Pad(GamepadInput.RightStickX)], InputActionKind.Axis),
            new(InputActionIds.PanVertical, GamepadGroup, "Pan / scroll vertically (right stick)", InputScope.Reader, Always, [Pad(GamepadInput.RightStickY)], InputActionKind.Axis),
            new(InputActionIds.ZoomAxis, GamepadGroup, "Zoom (triggers)", InputScope.Reader, Always, [Pad(GamepadInput.Triggers)], InputActionKind.Axis),

            App(InputActionIds.CloseCurrentView, GeneralGroup, "Close the current overlay or view", InputScope.Global, true, K(Key.Escape), Pad(GamepadInput.B)),
            App(InputActionIds.NavigateBack, GeneralGroup, "Navigate back", InputScope.Global, true, K(Key.BrowserBack), Mouse(MouseButton.XButton1), Wheel(WheelDirection.Left)),
            App(InputActionIds.NavigateForward, GeneralGroup, "Navigate forward", InputScope.Global, false, K(Key.BrowserForward), Mouse(MouseButton.XButton2), Wheel(WheelDirection.Right)),
            App(InputActionIds.OpenQuickOpen, GeneralGroup, "Quick open", InputScope.Global, true, K(Key.P, Ctrl), K(Key.K, Ctrl), Pad(GamepadInput.Start)),
            App(InputActionIds.OpenShortcutSheet, GeneralGroup, "Keyboard shortcuts", InputScope.Global, false, K(Key.F1)),
            App(InputActionIds.OpenSettings, GeneralGroup, "Open Preferences", InputScope.Global, false, K(Key.OemComma, Ctrl)),
            App(InputActionIds.CycleScreenForward, GeneralGroup, "Next screen", InputScope.Global, false, K(Key.Tab, Ctrl)),
            App(InputActionIds.CycleScreenBackward, GeneralGroup, "Previous screen", InputScope.Global, false, K(Key.Tab, Ctrl | Shift)),
            App(InputActionIds.Undo, GeneralGroup, "Undo metadata edit", InputScope.Global, false, K(Key.Z, Ctrl)),
            App(InputActionIds.Redo, GeneralGroup, "Redo metadata edit", InputScope.Global, false, K(Key.Y, Ctrl)),
            App(InputActionIds.Quit, GeneralGroup, "Quit", InputScope.Global, false, K(Key.Q, Ctrl)),
            App(InputActionIds.FocusSearch, GeneralGroup, "Focus the search box", InputScope.Global, false, K(Key.F, Ctrl), K(Key.OemQuestion)),
            App(InputActionIds.ToggleSidebar, GeneralGroup, "Toggle the sidebar", InputScope.Global, false, K(Key.F6, Shift)),

            Canon(InputActionIds.FocusUp, "Move up", Key.Up, Pad(GamepadInput.DPadUp), Pad(GamepadInput.LeftStickUp)),
            Canon(InputActionIds.FocusDown, "Move down", Key.Down, Pad(GamepadInput.DPadDown), Pad(GamepadInput.LeftStickDown)),
            Canon(InputActionIds.FocusLeft, "Move left", Key.Left, Pad(GamepadInput.DPadLeft), Pad(GamepadInput.LeftStickLeft)),
            Canon(InputActionIds.FocusRight, "Move right", Key.Right, Pad(GamepadInput.DPadRight), Pad(GamepadInput.LeftStickRight)),
            Canon(InputActionIds.FocusFirst, "Go to the first item", Key.Home),
            Canon(InputActionIds.FocusLast, "Go to the last item", Key.End),
            Canon(InputActionIds.ItemPageUp, "Page up in a list or grid", Key.PageUp),
            Canon(InputActionIds.ItemPageDown, "Page down in a list or grid", Key.PageDown),
            Canon(InputActionIds.Activate, "Open / press the focused item", Key.Enter, Pad(GamepadInput.A)),
            Canon(InputActionIds.ToggleSelect, "Toggle the focused item", Key.Space),
            Canon(InputActionIds.RenameItem, "Rename the focused item", Key.F2),
            Canon(InputActionIds.DeleteItem, "Remove the focused item", Key.Delete),
            App(InputActionIds.ContextMenu, AllScreensGroup, "Open the context menu", InputScope.Global, false, Pad(GamepadInput.Y)),
            new(InputActionIds.Refresh, AllScreensGroup, "Refresh the screen", InputScope.Global, Always, [K(Key.F5)], FormerIds: ["Library.Refresh"]),
            App(InputActionIds.NewItem, AllScreensGroup, "New list, collection or item", InputScope.Global, false, K(Key.N, Ctrl)),
            App(InputActionIds.Save, AllScreensGroup, "Save", InputScope.Global, true, K(Key.S, Ctrl)),
            App(InputActionIds.TabPrevious, AllScreensGroup, "Previous tab", InputScope.Global, false, K(Key.PageUp, Ctrl), Pad(GamepadInput.LeftShoulder)),
            App(InputActionIds.TabNext, AllScreensGroup, "Next tab", InputScope.Global, false, K(Key.PageDown, Ctrl), Pad(GamepadInput.RightShoulder)),
            new(InputActionIds.ScrollVertical, AllScreensGroup, "Scroll up / down (right stick)", InputScope.Global, Always, [Pad(GamepadInput.RightStickY)], InputActionKind.Axis),
            new(InputActionIds.ScrollHorizontal, AllScreensGroup, "Scroll left / right (right stick)", InputScope.Global, Always, [Pad(GamepadInput.RightStickX)], InputActionKind.Axis),

            new(InputActionIds.BookNextPage, BookReaderGroup, "Next page", InputScope.BookReader, Always, [K(Key.Right), K(Key.PageDown), K(Key.Space)]),
            new(InputActionIds.BookPreviousPage, BookReaderGroup, "Previous page", InputScope.BookReader, Always, [K(Key.Left), K(Key.PageUp)]),
            new(InputActionIds.BookAnnouncePosition, BookReaderGroup, "Announce reading position", InputScope.BookReader, Always, [K(Key.W, Ctrl | Shift)]),
            new(InputActionIds.BookJumpBack, BookReaderGroup, "Back to previous position (after a jump)", InputScope.BookReader, Always, [K(Key.Left, Alt)]),
            new(InputActionIds.BookLookUp, BookReaderGroup, "Look up the selected word", InputScope.BookReader, Always, [K(Key.L)]),
            new(InputActionIds.BookSpeakToggle, BookReaderGroup, "Read aloud start / stop", InputScope.BookReader, Always, [K(Key.T)]),
            new(InputActionIds.BookSpeakPause, BookReaderGroup, "Read aloud pause / resume", InputScope.BookReader, Always, [K(Key.T, Shift)]),
            new(InputActionIds.BookSpeakFaster, BookReaderGroup, "Read aloud faster", InputScope.BookReader, Always, [K(Key.Up, Ctrl)]),
            new(InputActionIds.BookSpeakSlower, BookReaderGroup, "Read aloud slower", InputScope.BookReader, Always, [K(Key.Down, Ctrl)]),
            new(InputActionIds.BookRulerToggle, BookReaderGroup, "Reading ruler on / off", InputScope.BookReader, Always, [K(Key.R)]),
            new(InputActionIds.BookRulerLineUp, BookReaderGroup, "Reading ruler up one line", InputScope.BookReader, Always, [K(Key.Up, Alt)]),
            new(InputActionIds.BookRulerLineDown, BookReaderGroup, "Reading ruler down one line", InputScope.BookReader, Always, [K(Key.Down, Alt)]),
            new(InputActionIds.BookAutoScrollToggle, BookReaderGroup, "Auto-scroll start / stop", InputScope.BookReader, Always, [K(Key.A)]),
            new(InputActionIds.BookAutoScrollFaster, BookReaderGroup, "Auto-scroll faster", InputScope.BookReader, Always, [K(Key.OemPeriod)]),
            new(InputActionIds.BookAutoScrollSlower, BookReaderGroup, "Auto-scroll slower", InputScope.BookReader, Always, [K(Key.OemComma)]),

            new(InputActionIds.CompareNextPage, CompareGroup, "Next page", InputScope.Compare, Always, [K(Key.Right), K(Key.PageDown)]),
            new(InputActionIds.ComparePreviousPage, CompareGroup, "Previous page", InputScope.Compare, Always, [K(Key.Left), K(Key.PageUp)]),
            new(InputActionIds.CompareFirstPage, CompareGroup, "First page", InputScope.Compare, Always, [K(Key.Home)]),
            new(InputActionIds.CompareFlip, CompareGroup, "Flip between the two", InputScope.Compare, Always, [K(Key.Space), K(Key.F)]),
            new(InputActionIds.CompareToggleMode, CompareGroup, "Switch comparison mode", InputScope.Compare, Always, [K(Key.M)]),
            new(InputActionIds.CompareResetView, CompareGroup, "Reset zoom and pan", InputScope.Compare, Always, [K(Key.D0)]),
            new(InputActionIds.CompareKeepA, CompareGroup, "Keep A", InputScope.Compare, Always, [K(Key.D1)]),
            new(InputActionIds.CompareKeepB, CompareGroup, "Keep B", InputScope.Compare, Always, [K(Key.D2)]),

            new(InputActionIds.ScrapeMatchNext, ScraperGroup, "Next run", InputScope.ScrapeMatch, Always, [K(Key.J)]),
            new(InputActionIds.ScrapeMatchPrevious, ScraperGroup, "Previous run", InputScope.ScrapeMatch, Always, [K(Key.K)]),
            new(InputActionIds.ScrapeMatchExpand, ScraperGroup, "Show why a run scored what it did", InputScope.ScrapeMatch, Always, [K(Key.Right)]),
            new(InputActionIds.ScrapeMatchCollapse, ScraperGroup, "Hide the reasons", InputScope.ScrapeMatch, Always, [K(Key.Left)]),
            new(InputActionIds.ScrapeMatchAccept, ScraperGroup, "Use the selected match", InputScope.ScrapeMatch, Always, [K(Key.Enter)]),

            App(InputActionIds.BooksSelectAll, BooksGroup, "Select all", InputScope.Books, false, K(Key.A, Ctrl)),
            App(InputActionIds.BooksTogglePreview, BooksGroup, "Toggle book details panel", InputScope.Books, false, K(Key.B, Ctrl)),
            App(InputActionIds.BooksEditSelection, BooksGroup, "Edit properties of the selection", InputScope.Books, false, K(Key.I, Ctrl)),
            App(InputActionIds.BooksDeleteSelection, BooksGroup, "Remove the selection", InputScope.Books, false, K(Key.Delete)),

            App(InputActionIds.CastContinue, CastGroup, "Continue reading", InputScope.Cast, false, K(Key.R)),
            App(InputActionIds.CastFlip, CastGroup, "Flip the card", InputScope.Cast, false, K(Key.F)),
            App(InputActionIds.CastPin, CastGroup, "Pin or unpin", InputScope.Cast, false, K(Key.P)),
            App(InputActionIds.CastEdit, CastGroup, "Edit details", InputScope.Cast, false, K(Key.E)),
            App(InputActionIds.CastUnreadOnly, CastGroup, "Show unread only", InputScope.Cast, false, K(Key.U)),
            App(InputActionIds.CastPrevious, CastGroup, "Previous in the cast", InputScope.Cast, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.CastNext, CastGroup, "Next in the cast", InputScope.Cast, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.CastOpenIndex, CastGroup, "Open the cast", InputScope.Cast, false, K(Key.C)),
            App(InputActionIds.WantedRequest, WantedGroup, "Request the focused release", InputScope.Wanted, false, K(Key.R)),
            App(InputActionIds.WantedFollow, WantedGroup, "Follow the focused release's series", InputScope.Wanted, false, K(Key.F)),
            App(InputActionIds.WantedHide, WantedGroup, "Hide the focused release", InputScope.Wanted, false, K(Key.H)),
            App(InputActionIds.WantedTabPrevious, WantedGroup, "Previous Wanted tab", InputScope.Wanted, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.WantedTabNext, WantedGroup, "Next Wanted tab", InputScope.Wanted, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.CastWant, CastGroup, "Add or remove the focused issue from Wanted", InputScope.Cast, false, K(Key.W)),
            App(InputActionIds.CastTab1, CastGroup, "Tab 1", InputScope.Cast, false, K(Key.D1)),
            App(InputActionIds.CastTab2, CastGroup, "Tab 2", InputScope.Cast, false, K(Key.D2)),
            App(InputActionIds.CastTab3, CastGroup, "Tab 3", InputScope.Cast, false, K(Key.D3)),
            App(InputActionIds.CastTab4, CastGroup, "Tab 4", InputScope.Cast, false, K(Key.D4)),
            App(InputActionIds.CastTab5, CastGroup, "Tab 5", InputScope.Cast, false, K(Key.D5)),
            App(InputActionIds.CastTab6, CastGroup, "Tab 6", InputScope.Cast, false, K(Key.D6)),

            App(InputActionIds.DetailBack, DetailGroup, "Back to the previous screen", InputScope.Detail, false, K(Key.Back)),
            App(InputActionIds.DetailContinue, DetailGroup, "Continue reading", InputScope.Detail, false, K(Key.Enter, Ctrl)),
            App(InputActionIds.DetailEdit, DetailGroup, "Edit properties of the selected issues", InputScope.Detail, false, K(Key.I, Ctrl), K(Key.E)),
            App(InputActionIds.DetailRead, DetailGroup, "Read the picked issue or chapter", InputScope.Detail, false, K(Key.R)),
            App(InputActionIds.DetailToggleRead, DetailGroup, "Mark the picked issue read or unread", InputScope.Detail, false, K(Key.M)),
            App(InputActionIds.DetailSelect, DetailGroup, "Select the focused issue", InputScope.Detail, false, K(Key.X)),
            App(InputActionIds.DetailNextView, DetailGroup, "Next view of the issue list", InputScope.Detail, false, K(Key.V)),
            App(InputActionIds.DetailTab1, DetailGroup, "First tab", InputScope.Detail, false, K(Key.D1)),
            App(InputActionIds.DetailTab2, DetailGroup, "Second tab", InputScope.Detail, false, K(Key.D2)),
            App(InputActionIds.DetailTab3, DetailGroup, "Third tab", InputScope.Detail, false, K(Key.D3)),
            App(InputActionIds.DetailTab4, DetailGroup, "Fourth tab", InputScope.Detail, false, K(Key.D4)),
            App(InputActionIds.DetailTab5, DetailGroup, "Fifth tab", InputScope.Detail, false, K(Key.D5)),
            App(InputActionIds.DetailTab6, DetailGroup, "Sixth tab", InputScope.Detail, false, K(Key.D6)),
            App(InputActionIds.DetailTab7, DetailGroup, "Seventh tab", InputScope.Detail, false, K(Key.D7)),

            App(InputActionIds.SmartDuplicate, SmartListsGroup, "Duplicate the smart list", InputScope.SmartLists, false, K(Key.D, Ctrl)),
            App(InputActionIds.SmartNew, SmartListsGroup, "New smart list", InputScope.SmartLists, false, K(Key.N)),
            App(InputActionIds.SmartEditRules, SmartListsGroup, "Show or hide the rules panel", InputScope.SmartLists, false, K(Key.E)),
            App(InputActionIds.SmartAllLists, SmartListsGroup, "Show all lists", InputScope.SmartLists, false, K(Key.L)),
            App(InputActionIds.SmartPrevList, SmartListsGroup, "Previous list", InputScope.SmartLists, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.SmartNextList, SmartListsGroup, "Next list", InputScope.SmartLists, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.SmartRename, SmartListsGroup, "Rename the smart list", InputScope.SmartLists, false, K(Key.F2)),
            App(InputActionIds.SmartRead, SmartListsGroup, "Read the focused cover", InputScope.SmartLists, false, K(Key.R)),
            App(InputActionIds.SmartSelect, SmartListsGroup, "Select the focused cover", InputScope.SmartLists, false, K(Key.X)),
            App(InputActionIds.SmartMarkRead, SmartListsGroup, "Mark read", InputScope.SmartLists, false, K(Key.M)),
            App(InputActionIds.SmartTheme, SmartListsGroup, "Ink or newsprint theme", InputScope.SmartLists, false, K(Key.T)),
            App(InputActionIds.SmartHelp, SmartListsGroup, "Show the shortcut sheet", InputScope.SmartLists, false, K(Key.OemQuestion, Shift)),

            App(InputActionIds.ReadingEditOrder, ReadingListsGroup, "Edit the order of the list", InputScope.ReadingLists, false, K(Key.E)),
            App(InputActionIds.ReadingAddIssues, ReadingListsGroup, "Add issues to the list", InputScope.ReadingLists, false, K(Key.A)),
            App(InputActionIds.ReadingToggleView, ReadingListsGroup, "Path or covers", InputScope.ReadingLists, false, K(Key.V)),
            App(InputActionIds.ReadingJumpNext, ReadingListsGroup, "Jump to the up next issue", InputScope.ReadingLists, false, K(Key.U)),
            App(InputActionIds.ReadingPrevList, ReadingListsGroup, "Previous list", InputScope.ReadingLists, false, K(Key.OemOpenBrackets)),
            App(InputActionIds.ReadingNextList, ReadingListsGroup, "Next list", InputScope.ReadingLists, false, K(Key.OemCloseBrackets)),
            App(InputActionIds.ReadingRename, ReadingListsGroup, "Rename the list", InputScope.ReadingLists, false, K(Key.F2)),

            App(InputActionIds.ToggleLibraryPreview, LibraryGroup, "Toggle the preview panel", InputScope.Library, false, K(Key.B, Ctrl)),

            App(InputActionIds.ListOptions, LibraryGroup, "List options", InputScope.Global, false, K(Key.L, Ctrl)),
            App(InputActionIds.SaveListLayout, LibraryGroup, "Save list layout", InputScope.Global, false),
            App(InputActionIds.EditListLayouts, LibraryGroup, "Edit layouts", InputScope.Global, false, K(Key.L, Ctrl | Alt)),

            App(InputActionIds.LibraryEdit, LibraryGroup, "Edit properties (bulk edit for several)", InputScope.Library, false, K(Key.I, Ctrl)),
            App(InputActionIds.LibraryRate0, LibraryGroup, "Rating: none", InputScope.Library, false, K(Key.D0, Alt | Shift)),
            App(InputActionIds.LibraryRate1, LibraryGroup, "Rating: 1 star", InputScope.Library, false, K(Key.D1, Alt | Shift)),
            App(InputActionIds.LibraryRate2, LibraryGroup, "Rating: 2 stars", InputScope.Library, false, K(Key.D2, Alt | Shift)),
            App(InputActionIds.LibraryRate3, LibraryGroup, "Rating: 3 stars", InputScope.Library, false, K(Key.D3, Alt | Shift)),
            App(InputActionIds.LibraryRate4, LibraryGroup, "Rating: 4 stars", InputScope.Library, false, K(Key.D4, Alt | Shift)),
            App(InputActionIds.LibraryRate5, LibraryGroup, "Rating: 5 stars", InputScope.Library, false, K(Key.D5, Alt | Shift)),
            App(InputActionIds.LibraryMarkRead, LibraryGroup, "Mark as read", InputScope.Library, false, K(Key.R, Alt | Shift)),
            App(InputActionIds.LibraryMarkUnread, LibraryGroup, "Mark as unread", InputScope.Library, false, K(Key.U, Alt | Shift)),
            App(InputActionIds.LibraryReveal, LibraryGroup, "Show in Explorer", InputScope.Library, false, K(Key.G, Ctrl)),
            App(InputActionIds.LibraryCopyData, LibraryGroup, "Copy data", InputScope.Library, false, K(Key.C, Ctrl)),
            App(InputActionIds.LibraryPasteData, LibraryGroup, "Paste data", InputScope.Library, false, K(Key.V, Ctrl)),
            App(InputActionIds.LibraryCopyPaths, LibraryGroup, "Copy file paths", InputScope.Library, false, K(Key.C, Ctrl | Shift)),
            App(InputActionIds.LibraryPeek, LibraryGroup, "Peek at the focused cover", InputScope.Library, false, K(Key.Space, Ctrl)),
            App(InputActionIds.LibraryCommandBox, LibraryGroup, "Command box", InputScope.Library, false, K(Key.K, Ctrl), K(Key.OemQuestion)),
            App(InputActionIds.LibraryReadFocused, LibraryGroup, "Read the focused cover", InputScope.Library, false, K(Key.R)),
            App(InputActionIds.LibraryMarkFocusedRead, LibraryGroup, "Mark the focused cover read", InputScope.Library, false, K(Key.M)),
            App(InputActionIds.LibrarySelectFocused, LibraryGroup, "Select the focused cover", InputScope.Library, false, K(Key.X)),
            App(InputActionIds.LibraryToggleStage, LibraryGroup, "Hide or show the stage", InputScope.Library, false, K(Key.S)),
            App(InputActionIds.LibraryCoverSize, LibraryGroup, "Bigger or smaller covers", InputScope.Library, false, K(Key.D)),
            App(InputActionIds.LibraryNewsprint, LibraryGroup, "Ink or newsprint theme", InputScope.Library, false, K(Key.T)),
            App(InputActionIds.LibraryShortcutSheet, LibraryGroup, "Show the shortcut sheet", InputScope.Library, false, K(Key.OemQuestion, Shift)),
            App(InputActionIds.LibrarySurprise, LibraryGroup, "Surprise me with something unread", InputScope.Library, false, K(Key.G), K(Key.G, Ctrl | Shift)),
            App(InputActionIds.LibrarySelectAll, LibraryGroup, "Select all", InputScope.Library, false, K(Key.A, Ctrl)),
            App(InputActionIds.LibraryDeleteSelection, LibraryGroup, "Delete the selection", InputScope.Library, false, K(Key.Delete)),
        };
    }
}
