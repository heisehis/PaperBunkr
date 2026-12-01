using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists;

namespace Paperbunkr.App.ViewModels;

public partial class SmartListConditionViewModel : ViewModelBase
{
    public static IReadOnlyList<FieldOption> FieldOptionsFor(SmartListTargetKind kind) => kind switch
    {
        SmartListTargetKind.Series => SeriesSmartListCatalog.Definitions.Values
            .OrderBy(d => d.Label)
            .Select(d => new FieldOption(d.Field, d.Label))
            .ToList(),
        SmartListTargetKind.Novel => NovelSmartListCatalog.Definitions.Values
            .OrderBy(d => d.Label)
            .Select(d => new FieldOption(d.Field, d.Label))
            .ToList(),
        _ => SmartListCatalog.Definitions.Values
            .OrderBy(d => d.Label)
            .Select(d => new FieldOption(d.Field, d.Label))
            .Append(new FieldOption(SmartListField.AllProperties, "All Properties"))
            .Append(new FieldOption(SmartListField.CustomValue, "Custom Value"))
            .Append(new FieldOption(SmartListField.Duplicate, "Duplicate"))
            .Append(new FieldOption(SmartListField.HasProposedValue, "Has Proposed Value"))
            .Append(new FieldOption(SmartListField.SameXDifferentY, "Same X, Different Y"))
            .Append(new FieldOption(SmartListField.VirtualTag, "Virtual Tag"))
            .Concat(PluginFieldTypeRegistry.All.Select(f => new FieldOption(SmartListField.CustomValue, f.Label, f.StorageName)))
            .ToList(),
    };

    private static bool TryGetDefinition(SmartListTargetKind kind, SmartListField field, out SmartListFieldDefinition definition)
    {
        var definitions = kind switch
        {
            SmartListTargetKind.Series => SeriesSmartListCatalog.Definitions,
            SmartListTargetKind.Novel => NovelSmartListCatalog.Definitions,
            _ => SmartListCatalog.Definitions,
        };
        return definitions.TryGetValue(field, out definition!);
    }

    private readonly SmartListCondition _condition;
    private readonly SmartListTargetKind _targetKind;
    private readonly Action<SmartListConditionViewModel> _onRemove;
    private readonly Action _onChanged;

    public SmartListConditionViewModel(
        SmartListCondition condition,
        SmartListTargetKind targetKind,
        Action<SmartListConditionViewModel> onRemove,
        Action onChanged,
        IReadOnlyList<VirtualTagOption>? virtualTagOptions = null)
    {
        _condition = condition;
        _targetKind = targetKind;
        _onRemove = onRemove;
        _onChanged = onChanged;
        VirtualTagOptions = virtualTagOptions ?? Array.Empty<VirtualTagOption>();
    }

    public SmartListCondition Condition => _condition;

    public IReadOnlyList<FieldOption> FieldOptions => FieldOptionsFor(_targetKind);

    public IReadOnlyList<VirtualTagOption> VirtualTagOptions { get; }

    public IReadOnlyList<SearchModeOption> SearchModeOptions => SearchModeOption.All;

    public FieldOption SelectedField
    {
        get => IsPluginField
            ? FieldOptions.FirstOrDefault(f => f.CustomValueName == _condition.CustomValueName)
            : FieldOptions.FirstOrDefault(f => f.Field == _condition.Field && f.CustomValueName is null);
        set
        {
            if (_condition.Field == value.Field && (value.CustomValueName is null ? !IsPluginField : _condition.CustomValueName == value.CustomValueName))
            {
                return;
            }

            if (value.CustomValueName is not null)
            {
                _condition.CustomValueName = value.CustomValueName;
            }
            else if (IsPluginField)
            {
                _condition.CustomValueName = null;
            }

            _condition.Field = value.Field;
            _condition.Operator = OperatorOptions.FirstOrDefault().Operator;
            if (value.Field == SmartListField.AllProperties)
            {
                _condition.SearchMode ??= SearchMode.All;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedFieldText));
            OnPropertyChanged(nameof(OperatorOptions));
            OnPropertyChanged(nameof(OperatorNames));
            OnPropertyChanged(nameof(SelectedOperator));
            OnPropertyChanged(nameof(SelectedOperatorText));
            OnPropertyChanged(nameof(IsCustomValueField));
            OnPropertyChanged(nameof(IsPluginField));
            OnPropertyChanged(nameof(CustomValueName));
            OnPropertyChanged(nameof(IsVirtualTagField));
            OnPropertyChanged(nameof(IsAllPropertiesField));
            OnPropertyChanged(nameof(IsProposedValueField));
            OnPropertyChanged(nameof(IsSameXDifferentYField));
            OnPropertyChanged(nameof(Value2Watermark));
            OnPropertyChanged(nameof(ShowOperator));
            OnPropertyChanged(nameof(ValueWatermark));
            OnPropertyChanged(nameof(SelectedVirtualTag));
            OnPropertyChanged(nameof(SelectedVirtualTagText));
            OnPropertyChanged(nameof(SelectedSearchMode));
            OnPropertyChanged(nameof(SelectedSearchModeText));
            OnPropertyChanged(nameof(ShowValue2));
            OnPropertyChanged(nameof(ShowCaseToggle));
            _onChanged();
        }
    }

    public bool IsCustomValueField => _condition.Field == SmartListField.CustomValue && !IsPluginField;

    public bool IsPluginField => _condition.Field == SmartListField.CustomValue && PluginFieldTypeRegistry.TryGet(_condition.CustomValueName, out _);

    private SmartListDataType? PluginFieldType =>
        IsPluginField && PluginFieldTypeRegistry.TryGet(_condition.CustomValueName, out var pluginField) ? pluginField.Type : null;

    public bool IsDuplicateField => _condition.Field == SmartListField.Duplicate;

    public bool IsVirtualTagField => _condition.Field == SmartListField.VirtualTag;

    public bool IsAllPropertiesField => _condition.Field == SmartListField.AllProperties;

    public bool IsProposedValueField => _condition.Field == SmartListField.HasProposedValue;

    public bool ShowOperator => !IsDuplicateField && !IsProposedValueField && !IsSameXDifferentYField;

    public string ValueWatermark => IsProposedValueField ? "fields, e.g. number, year (blank = all)" : IsSameXDifferentYField ? "same: e.g. Series|Volume" : string.Empty;

    public bool IsSameXDifferentYField => _condition.Field == SmartListField.SameXDifferentY;

    public string Value2Watermark => IsSameXDifferentYField ? "but different: e.g. Format (optional)" : string.Empty;

    private bool IsTextLike =>
        PluginFieldType == SmartListDataType.Text ||
        IsCustomValueField || IsVirtualTagField || IsAllPropertiesField ||
        (TryGetDefinition(_targetKind, _condition.Field, out var def) && def.DataType == SmartListDataType.Text);

    public bool ShowCaseToggle => IsTextLike && !IsDuplicateField;

    public IReadOnlyList<OperatorOption> OperatorOptions
    {
        get
        {
            var dataType = TryGetDefinition(_targetKind, _condition.Field, out var def)
                ? def.DataType
                : SmartListDataType.Toggle;
            var operators = PluginFieldType is SmartListDataType pluginType
                ? SmartListOperatorLabels.For(pluginType)
                : IsCustomValueField || IsVirtualTagField || IsAllPropertiesField
                ? SmartListOperatorLabels.For(SmartListDataType.Text)
                : IsDuplicateField || IsProposedValueField || IsSameXDifferentYField
                    ? SmartListOperatorLabels.For(SmartListDataType.Toggle)
                    : SmartListOperatorLabels.For(dataType);
            return operators.Select(op => new OperatorOption(op, SmartListOperatorLabels.Labels[op])).ToList();
        }
    }

    public OperatorOption SelectedOperator
    {
        get => OperatorOptions.FirstOrDefault(o => o.Operator == _condition.Operator);
        set
        {
            if (_condition.Operator == value.Operator)
            {
                return;
            }

            _condition.Operator = value.Operator;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedOperatorText));
            OnPropertyChanged(nameof(ShowValue2));
            _onChanged();
        }
    }

    public bool Not
    {
        get => _condition.Not;
        set
        {
            if (_condition.Not == value)
            {
                return;
            }

            _condition.Not = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public bool IgnoreCase
    {
        get => _condition.IgnoreCase;
        set
        {
            if (_condition.IgnoreCase == value)
            {
                return;
            }

            _condition.IgnoreCase = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public bool ShowValue2 => IsSameXDifferentYField || _condition.Operator is SmartListOperator.InRange or SmartListOperator.DateInRange;

    public string Value
    {
        get => _condition.Value;
        set
        {
            if (_condition.Value == value)
            {
                return;
            }

            _condition.Value = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public string? Value2
    {
        get => _condition.Value2;
        set
        {
            _condition.Value2 = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public string? CustomValueName
    {
        get => _condition.CustomValueName;
        set
        {
            _condition.CustomValueName = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public VirtualTagOption? SelectedVirtualTag
    {
        get => _condition.VirtualTagId is int id ? VirtualTagOptions.FirstOrDefault(t => t.Id == id) : null;
        set
        {
            int? id = value?.Id;
            if (_condition.VirtualTagId == id)
            {
                return;
            }

            _condition.VirtualTagId = id;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedVirtualTagText));
            _onChanged();
        }
    }

    public SearchModeOption SelectedSearchMode
    {
        get => SearchModeOption.All.FirstOrDefault(o => o.Mode == (_condition.SearchMode ?? SearchMode.All));
        set
        {
            if ((_condition.SearchMode ?? SearchMode.All) == value.Mode)
            {
                return;
            }

            _condition.SearchMode = value.Mode;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedSearchModeText));
            _onChanged();
        }
    }

    public IReadOnlyList<string> FieldNames => FieldOptions.Select(o => o.Label).ToList();

    public IReadOnlyList<string> OperatorNames => OperatorOptions.Select(o => o.Label).ToList();

    public IReadOnlyList<string> SearchModeNames => SearchModeOptions.Select(o => o.Label).ToList();

    public IReadOnlyList<string> VirtualTagNames => VirtualTagOptions.Select(o => o.Name).ToList();

    public string SelectedFieldText
    {
        get => SelectedField.Label ?? string.Empty;
        set
        {
            var match = FieldOptions.FirstOrDefault(o => o.Label == value);
            if (match.Label is not null)
            {
                SelectedField = match;
            }
        }
    }

    public string SelectedOperatorText
    {
        get => SelectedOperator.Label ?? string.Empty;
        set
        {
            var match = OperatorOptions.FirstOrDefault(o => o.Label == value);
            if (match.Label is not null)
            {
                SelectedOperator = match;
            }
        }
    }

    public string SelectedSearchModeText
    {
        get => SelectedSearchMode.Label ?? string.Empty;
        set
        {
            var match = SearchModeOptions.FirstOrDefault(o => o.Label == value);
            if (match.Label is not null)
            {
                SelectedSearchMode = match;
            }
        }
    }

    public string SelectedVirtualTagText
    {
        get => SelectedVirtualTag?.Name ?? string.Empty;
        set
        {
            var match = VirtualTagOptions.FirstOrDefault(o => o.Name == value);
            SelectedVirtualTag = match.Name is null ? null : match;
        }
    }

    [RelayCommand]
    private void Remove() => _onRemove(this);
}
