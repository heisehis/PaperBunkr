namespace Paperbunkr.App.Services.Input;

public readonly record struct InputScope(string Name, int Priority, bool IsModal = false)
{
    public const int GlobalPriority = 0;

    public const int ScreenPriority = 100;

    public const int OverlayPriority = 200;

    public static readonly InputScope Global = new("Global", GlobalPriority);

    public static readonly InputScope Library = new("Library", ScreenPriority);
    public static readonly InputScope Home = new("Home", ScreenPriority);
    public static readonly InputScope SmartLists = new("SmartLists", ScreenPriority);
    public static readonly InputScope Insights = new("Insights", ScreenPriority);
    public static readonly InputScope Wanted = new("Wanted", ScreenPriority);
    public static readonly InputScope Continuity = new("Continuity", ScreenPriority);

    public static readonly InputScope Detail = new("Detail", ScreenPriority);

    public static readonly InputScope Cast = new("Cast", ScreenPriority);

    public static readonly InputScope Preferences = new("Preferences", ScreenPriority);

    public static readonly InputScope Editor = new("Editor", ScreenPriority);
    public static readonly InputScope Books = new("Books", ScreenPriority);
    public static readonly InputScope ReadingLists = new("ReadingLists", ScreenPriority);

    public static readonly InputScope Reader = new("Reader", ScreenPriority);

    public static readonly InputScope BookReader = new("BookReader", ScreenPriority);

    public static readonly InputScope PdfReader = new("PdfReader", ScreenPriority);

    public static readonly InputScope Compare = new("Compare", ScreenPriority);

    public static readonly InputScope Overlay = new("Overlay", OverlayPriority, IsModal: true);

    public static readonly InputScope ScrapeMatch = new("ScrapeMatch", OverlayPriority, IsModal: true);

    public bool IsGlobal => Priority == GlobalPriority && Name == "Global";

    public override string ToString() => Name;
}
