using System.Collections.Generic;
using FluentIcons.Common;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Models;

public sealed record DetailMetaBadge(string Text, Symbol? Icon = null, MarkFamily? Mark = null, string? MarkValue = null, string? StatusKind = null, int? MarkYear = null)
{
    public bool IsMark => Mark is not null;

    public bool IsStatus => StatusKind is not null;

    public bool IsPlain => !IsMark && !IsStatus;

    public Symbol IconGlyph => Icon ?? Symbol.Circle;
    public MarkFamily MarkOrDefault => Mark ?? MarkFamily.Publisher;

    public static IReadOnlyList<DetailMetaBadge> Build(
        string? publisher, string? statusLabel, bool isComplete,
        string? year, string? format, string? ageRating, string? languageIso,
        string? issueCountLabel = null, string? unreadLabel = null, string? statusKind = null)
    {
        var list = new List<DetailMetaBadge>();

        if (!string.IsNullOrWhiteSpace(publisher))
        {
            list.Add(new DetailMetaBadge(string.Empty, Mark: MarkFamily.Publisher, MarkValue: publisher,
                MarkYear: int.TryParse(year, out int publisherYear) ? publisherYear : null));
        }

        if (!string.IsNullOrWhiteSpace(statusLabel))
        {
            list.Add(SeriesStatusStyle.For(statusKind) is not null
                ? new DetailMetaBadge(statusLabel!, StatusKind: statusKind)
                : new DetailMetaBadge(statusLabel!, Icon: isComplete ? Symbol.CheckmarkCircle : Symbol.Circle));
        }

        if (!string.IsNullOrWhiteSpace(issueCountLabel))
        {
            list.Add(new DetailMetaBadge(issueCountLabel!, Icon: Symbol.TextBulletList));
        }

        if (!string.IsNullOrWhiteSpace(unreadLabel))
        {
            list.Add(new DetailMetaBadge(unreadLabel!, Icon: Symbol.CircleHalfFill));
        }

        if (!string.IsNullOrWhiteSpace(year))
        {
            list.Add(new DetailMetaBadge(year!, Icon: Symbol.Calendar));
        }

        if (!string.IsNullOrWhiteSpace(format))
        {
            list.Add(new DetailMetaBadge(string.Empty, Mark: MarkFamily.Format, MarkValue: format));
        }

        if (!string.IsNullOrWhiteSpace(ageRating))
        {
            list.Add(new DetailMetaBadge(string.Empty, Mark: MarkFamily.AgeRating, MarkValue: ageRating));
        }

        if (!string.IsNullOrWhiteSpace(languageIso))
        {
            list.Add(new DetailMetaBadge(string.Empty, Mark: MarkFamily.Language, MarkValue: languageIso));
        }

        return list;
    }
}
