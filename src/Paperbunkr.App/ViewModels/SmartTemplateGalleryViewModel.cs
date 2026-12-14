using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class SmartTemplateKindTab : ObservableObject
{
    public SmartTemplateKindTab(SmartListTargetKind kind, string label)
    {
        Kind = kind;
        Label = label;
    }

    public SmartListTargetKind Kind { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}

public partial class SmartTemplateCard : ObservableObject
{
    public SmartTemplateCard(SmartListTemplate? template, string name, string description, IReadOnlyList<string> chips, int? matchCount = null, IReadOnlyList<SmartResultCard>? covers = null)
    {
        Template = template;
        Name = name;
        Description = description;
        Chips = chips;
        MatchCount = matchCount;
        Covers = covers ?? [];
    }

    public int? MatchCount { get; }

    public string MatchLabel => $"{MatchCount} would match now";

    public SmartResultCard? FrontCover => Covers.Count > 0 ? Covers[0] : null;

    public SmartResultCard? MiddleCover => Covers.Count > 1 ? Covers[1] : null;

    public SmartResultCard? BackCover => Covers.Count > 2 ? Covers[2] : null;

    public bool HasMatchCount => MatchCount is not null;

    public IReadOnlyList<SmartResultCard> Covers { get; }

    public SmartListTemplate? Template { get; }

    public bool IsBlank => Template is null;

    public string Name { get; }

    public string Description { get; }

    public IReadOnlyList<string> Chips { get; }

    [ObservableProperty]
    private bool _isSelected;
}

public partial class SmartTemplateGalleryViewModel : ObservableObject
{
    private readonly Action<SmartListTargetKind, SmartListTemplate?> _create;

    public Action? ImportRequested { get; set; }

    [RelayCommand]
    private void Import()
    {
        IsOpen = false;
        ImportRequested?.Invoke();
    }

    private readonly Func<SmartListTargetKind, SmartListTemplate?, (int Count, IReadOnlyList<SmartResultCard> Covers)>? _preview;

    public SmartTemplateGalleryViewModel(
        Action<SmartListTargetKind, SmartListTemplate?> create,
        Func<SmartListTargetKind, SmartListTemplate?, (int Count, IReadOnlyList<SmartResultCard> Covers)>? preview = null)
    {
        _create = create;
        _preview = preview;
        Kinds =
        [
            new SmartTemplateKindTab(SmartListTargetKind.Issue, "Issues"),
            new SmartTemplateKindTab(SmartListTargetKind.Series, "Series"),
            new SmartTemplateKindTab(SmartListTargetKind.Novel, "Novels"),
        ];
    }

    public IReadOnlyList<SmartTemplateKindTab> Kinds { get; }

    public ObservableCollection<SmartTemplateCard> Cards { get; } = new();

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private SmartListTargetKind _kind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CreateLabel))]
    private SmartTemplateCard? _selectedCard;

    public string CreateLabel => SelectedCard is { IsBlank: false } card ? $"Create from \"{card.Name}\"" : "Create blank list";

    public void Open(SmartListTargetKind kind)
    {
        ShowKind(kind);
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void SelectKind(SmartTemplateKindTab? tab)
    {
        if (tab is not null)
        {
            ShowKind(tab.Kind);
        }
    }

    [RelayCommand]
    private void SelectCard(SmartTemplateCard? card)
    {
        if (card is null)
        {
            return;
        }

        foreach (var other in Cards)
        {
            other.IsSelected = ReferenceEquals(other, card);
        }

        SelectedCard = card;
    }

    [RelayCommand]
    private void Create()
    {
        var template = SelectedCard?.Template;
        IsOpen = false;
        _create(Kind, template);
    }

    private void ShowKind(SmartListTargetKind kind)
    {
        Kind = kind;
        foreach (var tab in Kinds)
        {
            tab.IsActive = tab.Kind == kind;
        }

        Cards.Clear();
        Cards.Add(Card(kind, null, "Blank list", "Start with no rules and add your own.", []));
        foreach (var template in SmartListTemplateCatalog.For(kind))
        {
            Cards.Add(Card(kind, template, template.Name, template.Description, template.Rules.Select(r => Describe(template, r)).ToList()));
        }

        SelectCard(Cards[0]);
    }

    private SmartTemplateCard Card(SmartListTargetKind kind, SmartListTemplate? template, string name, string description, IReadOnlyList<string> chips)
    {
        if (_preview is null)
        {
            return new SmartTemplateCard(template, name, description, chips);
        }

        var preview = _preview(kind, template);
        return new SmartTemplateCard(template, name, description, chips, preview.Count, preview.Covers);
    }

    internal static string Describe(SmartListTemplate template, SmartListTemplateRule rule)
    {
        var definition = SmartListTemplateCatalog.DefinitionsFor(template.Kind)[rule.Field];
        if (definition.DataType == SmartListDataType.Toggle)
        {
            bool wanted = bool.TryParse(rule.Value, out bool b) && b;
            bool positive = wanted == (rule.Operator == SmartListOperator.Is) != rule.Not;
            return positive ? definition.Label : $"Not {definition.Label}";
        }

        string op = SmartListOperatorLabels.Labels.TryGetValue(rule.Operator, out var label) ? label : rule.Operator.ToString();
        string value = rule.Operator is SmartListOperator.InRange or SmartListOperator.DateInRange
            ? $"{rule.Value}–{rule.Value2}"
            : rule.Value.Length == 0 ? "empty" : rule.Value;
        return $"{definition.Label} {(rule.Not ? "not " : string.Empty)}{op} {value}";
    }
}
