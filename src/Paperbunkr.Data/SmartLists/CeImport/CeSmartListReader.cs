using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists.CeImport;

public sealed class CeSmartListReader
{
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    private readonly PluginMatcherRegistry _plugins;

    public CeSmartListReader(PluginMatcherRegistry? plugins = null)
    {
        _plugins = plugins ?? PluginMatcherRegistry.Default;
    }

    public CeSmartListDraft Read(Stream stream, string fallbackName)
    {
        XDocument document;
        try
        {
            document = XDocument.Load(stream);
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException($"Not a ComicRack list: {ex.Message}", ex);
        }

        return Read(document, fallbackName);
    }

    public CeSmartListDraft Read(XDocument document, string fallbackName)
    {
        XElement? root = document.Root;
        if (root is null || root.Name.LocalName != "ReadingList")
        {
            throw new InvalidDataException("Not a ComicRack list (no ReadingList element).");
        }

        string name = root.Element("Name")?.Value.Trim() is { Length: > 0 } named ? named : fallbackName;
        var warnings = new List<CeImportWarning>();

        var rootMode = string.Equals((string?)root.Attribute("MatcherMode"), "Or", StringComparison.OrdinalIgnoreCase) ? SmartListGroupMode.Or : SmartListGroupMode.And;
        var rootGroup = new SmartListConditionGroup { Mode = rootMode };

        XElement? matchers = root.Element("Matchers");
        int sourceCount = matchers?.Elements("ComicBookMatcher").Count() ?? 0;
        if (matchers is not null)
        {
            ReadChildren(matchers, rootGroup, negated: false, name, warnings, wholeLibrary: true);
        }

        if (string.Equals(root.Element("Limit")?.Value, "true", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add(new CeImportWarning(name, "limit", "capped the list to a number of books, which isn't supported", CeWarningEffect.Widened));
        }

        if (Guid.TryParse(root.Element("BaseListId")?.Value, out Guid baseList) && baseList != Guid.Empty)
        {
            warnings.Add(new CeImportWarning(name, "base list", "restricted the list to (or excluded) the books of another list, which isn't supported", CeWarningEffect.Widened));
        }

        return new CeSmartListDraft
        {
            Name = name,
            List = new SmartList { Name = name, IsSystem = false, TargetKind = SmartListTargetKind.Issue, RootGroup = rootGroup },
            Warnings = warnings,
            IsEmpty = sourceCount > 0 && rootGroup.Conditions.Count == 0 && rootGroup.ChildGroups.Count == 0,
        };
    }

    private void ReadChildren(XElement parent, SmartListConditionGroup target, bool negated, string listName, List<CeImportWarning> warnings, bool wholeLibrary)
    {
        int conditionOrder = 0;
        int groupOrder = 0;
        CeWarningEffect effect = target.Mode == SmartListGroupMode.And ? CeWarningEffect.Widened : CeWarningEffect.Narrowed;

        int position = -1;
        foreach (XElement matcher in parent.Elements("ComicBookMatcher"))
        {
            position++;
            string type = (string?)matcher.Attribute(Xsi + "type") ?? string.Empty;
            bool not = string.Equals((string?)matcher.Attribute("Not"), "true", StringComparison.OrdinalIgnoreCase);

            if (type == CeMatcherMap.GroupType)
            {
                bool childNegated = negated ^ not;
                var mode = string.Equals((string?)matcher.Attribute("MatcherMode"), "Or", StringComparison.OrdinalIgnoreCase) ? SmartListGroupMode.Or : SmartListGroupMode.And;
                var group = new SmartListConditionGroup { Mode = childNegated ? Flip(mode) : mode, SortOrder = groupOrder };

                XElement? inner = matcher.Element("Matchers");
                bool hadChildren = inner?.Elements("ComicBookMatcher").Any() == true;
                if (inner is not null)
                {
                    ReadChildren(inner, group, childNegated, listName, warnings, wholeLibrary && position == 0);
                }

                if (hadChildren && group.Conditions.Count == 0 && group.ChildGroups.Count == 0)
                {
                    warnings.Add(new CeImportWarning(listName, "group", "has no condition that could be imported, so the whole group was dropped", effect));
                    continue;
                }

                target.ChildGroups.Add(group);
                groupOrder++;
                continue;
            }

            SmartListCondition? condition = BuildLeaf(matcher, type, out string detail);
            if (condition is null)
            {
                warnings.Add(new CeImportWarning(listName, Describe(matcher, type), detail, effect));
                continue;
            }

            if (condition.Field == SmartListField.SameXDifferentY && !(wholeLibrary && position == 0))
            {
                warnings.Add(new CeImportWarning(listName, Describe(matcher, type), "ran after other rules in ComicRack and only looked at the books they kept; here it looks at the whole library", CeWarningEffect.Approximated));
            }

            condition.Not ^= not ^ negated;
            condition.SortOrder = conditionOrder++;
            target.Conditions.Add(condition);
        }
    }

    private SmartListCondition? BuildLeaf(XElement matcher, string type, out string detail)
    {
        detail = string.Empty;
        string value = matcher.Element("MatchValue")?.Value ?? string.Empty;
        string value2 = matcher.Element("MatchValue2")?.Value ?? string.Empty;

        if (type == CeMatcherMap.PluginType)
        {
            string? key = (string?)matcher.Attribute("PluginKey");
            SmartListCondition? native = _plugins.TryCreate(key, value, value2);
            if (native is null)
            {
                detail = string.IsNullOrEmpty(key)
                    ? "is a script matcher with no key"
                    : "is a ComicRack script with no equivalent here yet";
            }

            return native;
        }

        if (!CeMatcherMap.TryGet(type, out CeMatcherMap.Entry? entry))
        {
            detail = CeMatcherMap.IsKnownUnsupportedSeriesDateMatcher(type)
                ? "is a series date matcher, which isn't supported yet"
                : "isn't a matcher type this app knows";
            return null;
        }

        int index = int.TryParse((string?)matcher.Attribute("MatchOperator"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        SmartListOperator? op = CeMatcherMap.OperatorFor(entry.Kind, index);
        if (op is null)
        {
            detail = $"uses operator {index}, which has no equivalent here";
            return null;
        }

        var condition = new SmartListCondition
        {
            Field = entry.Field,
            Operator = op.Value,
            IgnoreCase = !string.Equals((string?)matcher.Attribute("IgnoreCase"), "false", StringComparison.OrdinalIgnoreCase),
        };

        switch (entry.Kind)
        {
            case CeMatcherKind.String:
                condition.Value = value;
                break;
            case CeMatcherKind.CustomValue:
                condition.CustomValueName = value;
                condition.Value = value2;
                break;
            case CeMatcherKind.Number:
                condition.Value = Number(value);
                condition.Value2 = op == SmartListOperator.InRange ? Number(value2) : null;
                break;
            case CeMatcherKind.Date:
                condition.Value = value;
                condition.Value2 = op == SmartListOperator.DateInRange ? value2 : null;

                if (entry.Field == SmartListField.Published && string.IsNullOrWhiteSpace(value) && op is SmartListOperator.Is or SmartListOperator.IsAfter)
                {
                    bool isUnset = op == SmartListOperator.Is;
                    condition.Field = SmartListField.Year;
                    condition.Operator = isUnset ? SmartListOperator.LessThan : SmartListOperator.GreaterThan;
                    condition.Value = isUnset ? "1" : "0";
                    condition.Value2 = null;
                }

                break;
            case CeMatcherKind.Duplicate:
                condition.Value = string.Empty;
                break;
        }

        return condition;
    }

    private static string Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f.ToString(CultureInfo.InvariantCulture) : "-1";

    private static SmartListGroupMode Flip(SmartListGroupMode mode) => mode == SmartListGroupMode.And ? SmartListGroupMode.Or : SmartListGroupMode.And;

    private static string Describe(XElement matcher, string type)
    {
        if (type == CeMatcherMap.PluginType)
        {
            string? key = (string?)matcher.Attribute("PluginKey");
            return string.IsNullOrEmpty(key) ? "script matcher" : $"script '{key}'";
        }

        string friendly = type;
        foreach (string prefix in new[] { "ComicBook", "SmartList" })
        {
            if (friendly.StartsWith(prefix, StringComparison.Ordinal))
            {
                friendly = friendly[prefix.Length..];
                break;
            }
        }

        return friendly.EndsWith("Matcher", StringComparison.Ordinal) ? friendly[..^"Matcher".Length] : friendly;
    }
}
