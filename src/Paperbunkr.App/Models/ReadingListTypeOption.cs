using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record ReadingListTypeOption(ReadingListType Type, string Label)
{
    public static string FormatLabel(ReadingListType type) => Regex.Replace(type.ToString(), "(?<!^)([A-Z])", " $1");

    public static readonly ReadingListTypeOption[] All = System.Enum.GetValues<ReadingListType>()
        .Select(t => new ReadingListTypeOption(t, FormatLabel(t)))
        .ToArray();
}
