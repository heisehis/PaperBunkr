namespace Paperbunkr.App.Services.Input;

public static class InputScopeDisplay
{
    public static string Describe(InputScope scope, InputContext context)
    {
        string where = ScopeName(scope);
        string state = ContextName(context);
        return state.Length == 0 ? where : $"{where}, {state}";
    }

    public static string ScopeName(InputScope scope) => scope.Name switch
    {
        "Global" => "everywhere",
        "Reader" => "comic reader",
        "BookReader" => "book reader",
        "PdfReader" => "PDF reader",
        "SmartLists" => "smart lists",
        "ReadingLists" => "reading lists",
        "Detail" => "detail screens",
        "Cast" => "cast pages",
        "Editor" => "issue editors",
        "Compare" => "compare view",
        "ScrapeMatch" => "scraper match screen",
        "Overlay" => "dialogs and panels",
        _ => scope.Name.ToLowerInvariant(),
    };

    public static string ContextName(InputContext context) => context switch
    {
        InputContext.Always or InputContext.None => string.Empty,
        InputContext.Paged => "paged mode",
        InputContext.PagedUnzoomed => "paged mode, page fitted",
        InputContext.PagedZoomed => "paged mode, zoomed in",
        InputContext.Continuous => "continuous scroll",
        _ => "some reading modes",
    };
}
