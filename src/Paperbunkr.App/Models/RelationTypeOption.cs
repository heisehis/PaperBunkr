using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record RelationTypeOption(RelationType Type, string Label)
{
    public static string FormatLabel(RelationType type) => type switch
    {
        RelationType.TieIn => "Tie-in",
        RelationType.MainEventSeries => "Main event",
        _ => Regex.Replace(type.ToString(), "(?<!^)([A-Z])", " $1"),
    };

    public static readonly RelationTypeOption[] All = System.Enum.GetValues<RelationType>()
        .Select(t => new RelationTypeOption(t, FormatLabel(t)))
        .ToArray();
}
