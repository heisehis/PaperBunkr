using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services.Input;

public sealed record ShortcutRow(string Label, string Keys);

public sealed record ShortcutGroup(string Name, IReadOnlyList<ShortcutRow> Rows);

public static class ShortcutSheetBuilder
{
    public static string ScopeNameForScreen(string screen) => screen switch
    {
        "library" => "Library",
        "home" => "Home",
        "insights" => "Insights",
        "wanted" => "Wanted",
        "events" => "Continuity",
        "cast" => "Cast",
        "preferences" => "Preferences",
        "books" => "Books",
        "reading" => "ReadingLists",
        "smart" => "SmartLists",
        "detail" or "mangaDetail" or "bookDetail" => "Detail",
        "reader" => "Reader",
        "bookReader" => "BookReader",
        "pdfReader" => "PdfReader",
        "compare" => "Compare",
        _ => string.Empty,
    };

    public static IReadOnlyList<ShortcutGroup> Build(IInputService service, string screen)
    {
        string scopeName = ScopeNameForScreen(screen);
        var rows = new List<(string Group, string Label, string Keys)>();
        foreach (var info in service.Actions.All)
        {
            bool inScope = info.Scope.Name == "Global" || (scopeName.Length > 0 && info.Scope.Name == scopeName);
            if (!inScope)
            {
                continue;
            }

            var keys = service.GetBindings(info.Action)
                .Where(b => b.IsDefined && b.Kind == InputBindingKind.Key)
                .Select(InputBindingDisplay.Format)
                .Where(text => text.Length > 0)
                .Take(2)
                .ToList();
            if (keys.Count == 0)
            {
                continue;
            }

            rows.Add((info.Group, info.Label, string.Join(" / ", keys)));
        }

        return rows
            .GroupBy(r => r.Group, StringComparer.Ordinal)
            .Select(g => new ShortcutGroup(g.Key, g.Select(r => new ShortcutRow(r.Label, r.Keys)).ToList()))
            .ToList();
    }
}
