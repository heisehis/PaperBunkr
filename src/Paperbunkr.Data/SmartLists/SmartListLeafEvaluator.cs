using System.Text.RegularExpressions;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists;

internal static class SmartListLeafEvaluator
{
    public static bool EvaluateText(string value, SmartListCondition c)
    {
        StringComparison sc = c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return c.Operator switch
        {
            SmartListOperator.Is => value.Equals(c.Value, sc),
            SmartListOperator.IsNot => !value.Equals(c.Value, sc),
            SmartListOperator.Contains => value.Contains(c.Value, sc),
            SmartListOperator.ContainsAny => SplitValues(c.Value).Any(v => value.Contains(v, sc)),
            SmartListOperator.ContainsAll => SplitValues(c.Value).All(v => value.Contains(v, sc)),
            SmartListOperator.StartsWith => value.StartsWith(c.Value, sc),
            SmartListOperator.EndsWith => value.EndsWith(c.Value, sc),
            SmartListOperator.ListContains => ListContains(value, c),
            SmartListOperator.RegularExpression => RegexMatches(value, c),
            _ => false,
        };
    }

    private static bool ListContains(string value, SmartListCondition c)
    {
        string needle = c.Value.Trim();
        var comparer = c.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        return value
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(item => comparer.Equals(item, needle));
    }

    private static bool RegexMatches(string value, SmartListCondition c)
    {
        try
        {
            var options = c.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
            return Regex.IsMatch(value, c.Value, options, TimeSpan.FromMilliseconds(250));
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    public static IEnumerable<string> SplitValues(string raw) =>
        raw.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static bool EvaluateNumber(float value, SmartListCondition c)
    {
        float target = ParseFloat(c.Value);
        return c.Operator switch
        {
            SmartListOperator.Is => Math.Abs(value - target) < 0.0001f,
            SmartListOperator.IsNot => Math.Abs(value - target) >= 0.0001f,
            SmartListOperator.GreaterThan => value > target,
            SmartListOperator.LessThan => value < target,
            SmartListOperator.InRange => value >= target && value <= ParseFloat(c.Value2 ?? c.Value),
            _ => false,
        };
    }

    private static float ParseFloat(string s) => float.TryParse(s, out var f) ? f : 0f;

    public static bool EvaluateToggle(bool value, SmartListCondition c)
    {
        bool target = bool.TryParse(c.Value, out var b) && b;
        return c.Operator == SmartListOperator.IsNot ? value != target : value == target;
    }

    public static bool EvaluateDate(DateTime? value, SmartListCondition c)
    {
        if (value is not { } dt)
        {
            return false;
        }

        return c.Operator switch
        {
            SmartListOperator.Is => DateTime.TryParse(c.Value, out var eq) && dt.Date == eq.Date,
            SmartListOperator.IsAfter => DateTime.TryParse(c.Value, out var after) && dt.Date > after.Date,
            SmartListOperator.IsBefore => DateTime.TryParse(c.Value, out var before) && dt.Date < before.Date,
            SmartListOperator.WithinLastDays => int.TryParse(c.Value, out var days) && dt.Date >= DateTime.Today.AddDays(-days),
            SmartListOperator.DateInRange => DateTime.TryParse(c.Value, out var start)
                && DateTime.TryParse(c.Value2, out var end) && dt.Date >= start.Date && dt.Date <= end.Date,
            _ => false,
        };
    }
}
