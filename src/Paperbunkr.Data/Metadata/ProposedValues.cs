using System.Globalization;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Metadata;

public static class ProposedValues
{
    public static readonly IReadOnlyList<MetadataProposalField> CommittableFields =
    [
        MetadataProposalField.Title,
        MetadataProposalField.Format,
        MetadataProposalField.Volume,
        MetadataProposalField.Number,
        MetadataProposalField.Count,
        MetadataProposalField.Year,
    ];

    public static IReadOnlyList<MetadataProposalField> ParseFields(string? list)
    {
        var named = new HashSet<MetadataProposalField>();
        foreach (string token in (list ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse(token, ignoreCase: true, out MetadataProposalField field) && CommittableFields.Contains(field))
            {
                named.Add(field);
            }
        }

        return named.Count == 0 ? CommittableFields : CommittableFields.Where(named.Contains).ToList();
    }

    public static IReadOnlyList<(MetadataProposalField Field, string Value)> Pending(Issue issue, IReadOnlyCollection<MetadataProposalField> fields)
    {
        var result = new List<(MetadataProposalField, string)>();
        foreach (MetadataProposalField field in fields)
        {
            if (!StoredValueIsEmpty(issue, field))
            {
                continue;
            }

            string? value = issue.MetadataProposals
                .Where(p => p.Field == field && p.Status == MetadataProposalStatus.Accepted && !string.IsNullOrWhiteSpace(p.ProposedValue))
                .OrderByDescending(p => p.CreatedAt)
                .FirstOrDefault()?.ProposedValue;
            if (value is not null)
            {
                result.Add((field, value));
            }
        }

        return result;
    }

    public static bool Has(Issue issue, IReadOnlyCollection<MetadataProposalField> fields) => Pending(issue, fields).Count > 0;

    public static int Commit(Issue issue, IReadOnlyCollection<MetadataProposalField> fields) => Apply(issue, Pending(issue, fields));

    public static int Apply(Issue issue, IReadOnlyList<(MetadataProposalField Field, string Value)> pending)
    {
        int set = 0;
        foreach ((MetadataProposalField field, string value) in pending)
        {
            switch (field)
            {
                case MetadataProposalField.Title:
                    issue.Title = value;
                    break;
                case MetadataProposalField.Format:
                    issue.Format = value;
                    break;
                case MetadataProposalField.Volume:
                    issue.Volume = value;
                    break;
                case MetadataProposalField.Number:
                    issue.Number = value;
                    break;
                case MetadataProposalField.Count when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count):
                    issue.Count = count;
                    break;
                case MetadataProposalField.Year when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year):
                    issue.Year = year;
                    break;
                default:
                    continue;
            }

            set++;
        }

        return set;
    }

    private static bool StoredValueIsEmpty(Issue issue, MetadataProposalField field) => field switch
    {
        MetadataProposalField.Title => string.IsNullOrWhiteSpace(issue.Title),
        MetadataProposalField.Format => string.IsNullOrWhiteSpace(issue.Format),
        MetadataProposalField.Volume => string.IsNullOrWhiteSpace(issue.Volume),
        MetadataProposalField.Number => string.IsNullOrWhiteSpace(issue.Number),
        MetadataProposalField.Count => issue.Count is null,
        MetadataProposalField.Year => issue.Year is null,
        _ => false,
    };
}
