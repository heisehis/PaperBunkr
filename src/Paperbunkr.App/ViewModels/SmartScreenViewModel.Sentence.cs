using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class SmartScreenViewModel
{
    private static readonly string[] DayPresets = ["7", "30", "45", "90", "365"];

    public ObservableCollection<SentenceToken> Sentence { get; } = new();

    private static SmartListDataType DataTypeOf(SmartListTargetKind kind, SmartListField field)
    {
        var definitions = SmartListTemplateCatalog.DefinitionsFor(kind);
        return definitions.TryGetValue(field, out var definition) ? definition.DataType : SmartListDataType.Text;
    }

    private static string FieldLabel(SmartListTargetKind kind, SmartListCondition condition)
    {
        var options = SmartListConditionViewModel.FieldOptionsFor(kind);
        var match = options.FirstOrDefault(o => o.Field == condition.Field && (condition.Field != SmartListField.CustomValue || o.CustomValueName is null || o.CustomValueName == condition.CustomValueName));
        return match.Label ?? condition.Field.ToString();
    }

    private static string OperatorLabel(SmartListCondition condition)
    {
        string label = SmartListOperatorLabels.Labels.TryGetValue(condition.Operator, out var text) ? text : condition.Operator.ToString();
        if (condition.Operator == SmartListOperator.WithinLastDays)
        {
            label = "within the last";
        }

        return condition.Not ? $"not {label}" : label;
    }

    private static string ValueLabel(SmartListTargetKind kind, SmartListCondition condition, string value)
    {
        if (DataTypeOf(kind, condition.Field) == SmartListDataType.Toggle && bool.TryParse(value, out bool flag))
        {
            return flag ? "yes" : "no";
        }

        if (value.Length == 0)
        {
            return "empty";
        }

        return condition.Operator == SmartListOperator.WithinLastDays ? $"{value} days" : value;
    }

    private static string Describe(SmartList list)
    {
        string Words(SmartListConditionGroup group)
        {
            var parts = group.Conditions.OrderBy(c => c.SortOrder)
                .Select(c => $"{FieldLabel(list.TargetKind, c)} {OperatorLabel(c)} {ValueLabel(list.TargetKind, c, c.Value)}")
                .Concat(group.ChildGroups.OrderBy(g => g.SortOrder).Select(g => $"({Words(g)})"));
            return string.Join(group.Mode == SmartListGroupMode.Or ? " or " : " and ", parts);
        }

        string words = Words(list.RootGroup);
        return words.Length == 0 ? "Everything" : words;
    }

    private void BuildSentence()
    {
        var tokens = new List<SentenceToken>();
        if (_workingList is not null && RootGroup is not null && !IsPluginList)
        {
            string subject = _workingList.TargetKind switch
            {
                SmartListTargetKind.Series => "Series where",
                SmartListTargetKind.Novel => "Novels where",
                _ => "Issues where",
            };
            tokens.Add(Word(subject));
            int before = tokens.Count;
            Walk(RootGroup, tokens);
            if (tokens.Count == before)
            {
                tokens.Add(Word("anything is allowed"));
            }

            if (CanEditRules)
            {
                tokens.Add(new SentenceToken { Kind = SentenceTokenKind.AddRule, Text = "+ rule", Group = RootGroup, CanEdit = true });
            }
        }

        Sentence.Clear();
        foreach (var token in tokens)
        {
            Sentence.Add(token);
        }
    }

    private static SentenceToken Word(string text) => new() { Kind = SentenceTokenKind.Word, Text = text };

    private void Walk(SmartListGroupViewModel group, List<SentenceToken> tokens)
    {
        var kind = ActiveKind;
        bool first = true;

        void Connect()
        {
            if (!first)
            {
                tokens.Add(new SentenceToken { Kind = SentenceTokenKind.Connector, Text = group.IsOr ? "or" : "and", Group = group, CanEdit = CanEditRules });
            }

            first = false;
        }

        SentenceToken Token(SentenceTokenKind type, string text, SmartListConditionViewModel rule) =>
            new() { Kind = type, Text = text, Condition = rule, Group = group, CanEdit = CanEditRules };

        foreach (var rule in group.Conditions)
        {
            Connect();
            var condition = rule.Condition;
            tokens.Add(Token(SentenceTokenKind.Field, FieldLabel(kind, condition), rule));
            if (rule.IsAllPropertiesField)
            {
                tokens.Add(Token(SentenceTokenKind.Extra, $"in {rule.SelectedSearchModeText ?? "All properties"}", rule));
            }
            else if (rule.IsCustomValueField)
            {
                tokens.Add(Token(SentenceTokenKind.Extra, string.IsNullOrEmpty(rule.CustomValueName) ? "which value?" : rule.CustomValueName!, rule));
            }
            else if (rule.IsVirtualTagField)
            {
                tokens.Add(Token(SentenceTokenKind.Extra, string.IsNullOrEmpty(rule.SelectedVirtualTagText) ? "which tag?" : rule.SelectedVirtualTagText!, rule));
            }

            if (rule.ShowOperator)
            {
                tokens.Add(Token(SentenceTokenKind.Operator, OperatorLabel(condition), rule));
            }

            if (!rule.IsDuplicateField)
            {
                tokens.Add(Token(SentenceTokenKind.Value, ValueLabel(kind, condition, condition.Value), rule));
            }

            if (rule.ShowValue2)
            {
                tokens.Add(Word(rule.IsSameXDifferentYField ? "but different" : "and"));
                tokens.Add(Token(SentenceTokenKind.Value2, string.IsNullOrEmpty(condition.Value2) ? "empty" : condition.Value2!, rule));
            }
        }

        foreach (var child in group.ChildGroups)
        {
            Connect();
            tokens.Add(Word("("));
            Walk(child, tokens);
            tokens.Add(Word(")"));
        }
    }

    public SmartMenu? MenuFor(SentenceToken token)
    {
        if (!token.CanEdit || _workingList is null)
        {
            return null;
        }

        return token.Kind switch
        {
            SentenceTokenKind.Field => FieldMenu(token.Condition!),
            SentenceTokenKind.Extra => ExtraMenu(token.Condition!),
            SentenceTokenKind.Operator => OperatorMenu(token.Condition!),
            SentenceTokenKind.Value => ValueMenu(token.Condition!, second: false),
            SentenceTokenKind.Value2 => ValueMenu(token.Condition!, second: true),
            SentenceTokenKind.AddRule => AddRuleMenu(token.Group!),
            _ => null,
        };
    }

    public void ToggleConnector(SentenceToken token)
    {
        if (token is { CanEdit: true, Group: { } group })
        {
            group.ToggleModeCommand.Execute(null);
        }
    }

    private SmartMenu FieldMenu(SmartListConditionViewModel rule)
    {
        var items = rule.FieldOptions
            .Select(option => new SmartMenuItem(option.Label, () => { rule.SelectedField = option; RefreshSentenceAfterEdit(); }, isChecked: option.Label == rule.SelectedField.Label))
            .ToList();
        items.Insert(0, new SmartMenuItem("Remove this rule", () => RemoveRule(rule)));
        return new SmartMenu(items, "Search fields");
    }

    private void RefreshSentenceAfterEdit() => BuildSentence();

    public SmartMenu AddRuleMenu(SmartListGroupViewModel group)
    {
        var items = SmartListConditionViewModel.FieldOptionsFor(ActiveKind)
            .Select(option => new SmartMenuItem(option.Label, () =>
            {
                group.AddConditionCommand.Execute(null);
                if (group.Conditions.LastOrDefault() is { } added)
                {
                    added.SelectedField = option;
                }

                RefreshSentenceAfterEdit();
            }))
            .ToList();
        return new SmartMenu(items, "Which field?");
    }

    private SmartMenu? ExtraMenu(SmartListConditionViewModel rule)
    {
        if (rule.IsAllPropertiesField)
        {
            return new SmartMenu(rule.SearchModeOptions.Select(o => new SmartMenuItem(o.Label, () => { rule.SelectedSearchModeText = o.Label; BuildSentence(); })));
        }

        if (rule.IsVirtualTagField)
        {
            return new SmartMenu(rule.VirtualTagOptions.Select(o => new SmartMenuItem(o.Name, () => { rule.SelectedVirtualTagText = o.Name; BuildSentence(); })));
        }

        return new SmartMenu([], "Type the value name, then Enter", typed => { rule.CustomValueName = typed; BuildSentence(); });
    }

    private SmartMenu OperatorMenu(SmartListConditionViewModel rule)
    {
        var items = rule.OperatorOptions
            .Select(o => new SmartMenuItem(o.Label, () => { rule.SelectedOperator = o; BuildSentence(); }, isChecked: o.Operator == rule.Condition.Operator))
            .ToList();
        items.Add(new SmartMenuItem(rule.Not ? "Stop negating" : "Negate (not)", () => { rule.Not = !rule.Not; BuildSentence(); }));
        if (rule.ShowCaseToggle)
        {
            items.Add(new SmartMenuItem("Match case exactly", () => rule.IgnoreCase = !rule.IgnoreCase, isChecked: !rule.IgnoreCase));
        }

        return new SmartMenu(items);
    }

    private SmartMenu ValueMenu(SmartListConditionViewModel rule, bool second)
    {
        var kind = ActiveKind;
        var condition = rule.Condition;
        var type = DataTypeOf(kind, condition.Field);

        void Apply(string value)
        {
            if (second)
            {
                rule.Value2 = value;
            }
            else
            {
                rule.Value = value;
            }

            BuildSentence();
        }

        int CountFor(string value)
        {
            var probe = new SmartListCondition
            {
                Field = condition.Field,
                Operator = condition.Operator,
                Not = condition.Not,
                IgnoreCase = condition.IgnoreCase,
                Value = second ? condition.Value : value,
                Value2 = second ? value : condition.Value2,
                CustomValueName = condition.CustomValueName,
                VirtualTagId = condition.VirtualTagId,
                SearchMode = condition.SearchMode,
            };
            return _matcher.IdsFor(kind, probe).Count;
        }

        if (type == SmartListDataType.Toggle && !rule.IsProposedValueField && !rule.IsSameXDifferentYField)
        {
            return new SmartMenu(new[] { ("yes", "true"), ("no", "false") }
                .Select(o => new SmartMenuItem(o.Item1, () => Apply(o.Item2), CountFor(o.Item2).ToString(), condition.Value == o.Item2)));
        }

        IReadOnlyList<string> suggestions =
            condition.Operator == SmartListOperator.WithinLastDays ? DayPresets
            : type == SmartListDataType.Number ? _matcher.DistinctNumbers(kind, condition.Field, 16)
            : type == SmartListDataType.Text ? _matcher.DistinctText(kind, condition.Field, 24)
            : [];
        string current = second ? condition.Value2 ?? string.Empty : condition.Value;
        var items = suggestions
            .Select(v => new SmartMenuItem(v, () => Apply(v), CountFor(v).ToString(), string.Equals(v, current, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        string watermark = type == SmartListDataType.Date ? "yyyy-mm-dd, then Enter" : "Type a value, then Enter";
        var menu = new SmartMenu(items, watermark, Apply) { Query = string.Empty };
        return menu;
    }
}
