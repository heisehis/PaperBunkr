using System.Linq;
using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public sealed record EventMembershipRoleOption(EventMembershipRole Role, string Label)
{
    public static string FormatLabel(EventMembershipRole role) => Regex.Replace(role.ToString(), "(?<!^)([A-Z])", " $1");

    public static readonly EventMembershipRoleOption[] All = System.Enum.GetValues<EventMembershipRole>()
        .Select(r => new EventMembershipRoleOption(r, FormatLabel(r)))
        .ToArray();
}
