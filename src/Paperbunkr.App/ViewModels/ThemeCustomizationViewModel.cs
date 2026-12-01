using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.Theming;

namespace Paperbunkr.App.ViewModels;

public sealed partial class ThemeOverrideRowViewModel : ObservableObject
{
    private readonly Action<ThemeOverrideRowViewModel> _apply;
    private bool _loading;

    public ThemeOverrideRowViewModel(string label, string path, ThemeValueKind kind, string description, Action<ThemeOverrideRowViewModel> apply)
    {
        Label = label;
        Path = path;
        Kind = kind;
        Description = description;
        _apply = apply;
    }

    public string Label { get; }

    public string Path { get; }

    public ThemeValueKind Kind { get; }

    public string Description { get; }

    public bool IsColor => Kind == ThemeValueKind.Color;

    public bool PersonalizeOwns { get; init; }

    [ObservableProperty]
    private bool _isShown = true;

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _resolvedText = string.Empty;

    [ObservableProperty]
    private IBrush? _swatch;

    [ObservableProperty]
    private string _sourceText = string.Empty;

    [ObservableProperty]
    private bool _isOverridden;

    [ObservableProperty]
    private bool _isInvalid;

    public string AutomationName => $"{Label} override";

    partial void OnValueTextChanged(string value)
    {
        if (!_loading)
        {
            _apply(this);
        }
    }

    [RelayCommand]
    private void Reset() => ValueText = string.Empty;

    internal void Load(string? overrideValue, ResolvedToken? resolved)
    {
        _loading = true;
        try
        {
            ValueText = overrideValue ?? string.Empty;
            IsOverridden = !string.IsNullOrEmpty(overrideValue);
            IsInvalid = false;
            ResolvedText = resolved is null ? string.Empty : Format(resolved.Value);
            Swatch = resolved is { Value.Kind: ThemeValueKind.Color } ? new SolidColorBrush(resolved.Value.Color) : null;
            SourceText = ThemeCustomizationViewModel.DescribeSource(resolved?.Source);
        }
        finally
        {
            _loading = false;
        }
    }

    private static string Format(ThemeValue value) => value.Kind == ThemeValueKind.Number
        ? value.Number.ToString("0.##", CultureInfo.InvariantCulture)
        : value.ToString();
}

public sealed partial class ThemeCustomizationViewModel : ObservableObject
{
    public const string ScopeAllThemes = "All themes";
    public const string ScopeThisTheme = "This theme";
    public const string ScopeThisVariant = "This variant";

    private readonly ThemeService _service;
    private readonly Func<string?> _getGlobalAccent;
    private readonly Action<string?> _setGlobalAccent;
    private bool _refreshing;

    public ThemeCustomizationViewModel(ThemeService service, Func<string?> getGlobalAccent, Action<string?> setGlobalAccent)
    {
        _service = service;
        _getGlobalAccent = getGlobalAccent;
        _setGlobalAccent = setGlobalAccent;

        Rows = new ObservableCollection<ThemeOverrideRowViewModel>
        {
            Owned(Row("Accent", "action.primary", ThemeValueKind.Color, "Primary buttons, selection and links.")),
            Row("Background", "surface.canvas", ThemeValueKind.Color, "The app background."),
            Row("Cards", "surface.raised", ThemeValueKind.Color, "Cards and tiles on a panel."),
            Row("Text", "text.primary", ThemeValueKind.Color, "Body text."),
            Row("Secondary text", "text.secondary", ThemeValueKind.Color, "Descriptions and labels."),
            Row("Borders", "border.default", ThemeValueKind.Color, "Hairlines and control outlines."),
            Row("Success", "status.success", ThemeValueKind.Color, "Connected, done, passing."),
            Row("Danger", "status.danger", ThemeValueKind.Color, "Errors and destructive actions."),
            Owned(Row("Corner radius", "metrics.radius", ThemeValueKind.Number, "How round cards and buttons are, in pixels.")),
            Row("Primary button", ThemeTokenPaths.Component("button.primary", "normal", "background"), ThemeValueKind.Color, "The fill of the main action button. Its hover and pressed colours follow."),
            Row("Chip corners", ThemeTokenPaths.Component("chip", "normal", "radius"), ThemeValueKind.Number, "How round chips and tags are, in pixels."),
        };

        _service.OverridesChanged += Refresh;
        Refresh();
    }

    public IReadOnlyList<string> ScopeOptions { get; } = new[] { ScopeAllThemes, ScopeThisTheme, ScopeThisVariant };

    [ObservableProperty]
    private string _scopeText = ScopeAllThemes;

    public ObservableCollection<ThemeOverrideRowViewModel> Rows { get; }

    public ObservableCollection<string> Notes { get; } = new();

    [ObservableProperty]
    private bool _hasNotes;

    [ObservableProperty]
    private bool _boostContrast;

    [ObservableProperty]
    private bool _hasOverridesInScope;

    public IReadOnlyList<string> EffectQualityOptions { get; } = new[] { nameof(ThemeEffectQuality.High), nameof(ThemeEffectQuality.Balanced), nameof(ThemeEffectQuality.Performance) };

    [ObservableProperty]
    private string _effectQualityText = nameof(ThemeEffectQuality.High);

    [ObservableProperty]
    private bool _allowThemeLayouts;

    [ObservableProperty]
    private string _layoutSummary = string.Empty;

    [ObservableProperty]
    private bool _hasLayoutAdjustments;

    [ObservableProperty]
    private string _scopeSummary = string.Empty;

    public ThemeOverrideScope Scope => ScopeText switch
    {
        ScopeThisTheme => ThemeOverrideScope.Family,
        ScopeThisVariant => ThemeOverrideScope.Variant,
        _ => ThemeOverrideScope.Global,
    };

    partial void OnScopeTextChanged(string value) => Refresh();

    partial void OnBoostContrastChanged(bool value)
    {
        if (!_refreshing)
        {
            _service.SetBoostContrast(value);
        }
    }

    partial void OnEffectQualityTextChanged(string value)
    {
        if (!_refreshing && Enum.TryParse<ThemeEffectQuality>(value, ignoreCase: true, out var quality))
        {
            _service.SetEffectQuality(quality);
        }
    }

    partial void OnAllowThemeLayoutsChanged(bool value)
    {
        if (!_refreshing)
        {
            _service.SetAllowThemeLayouts(value);
        }
    }

    [RelayCommand]
    private void ResetLayout()
    {
        _service.ResetLayoutPatches();
        Refresh();
    }

    private ThemeOverrideRowViewModel Row(string label, string path, ThemeValueKind kind, string description) => new(label, path, kind, description, Apply);

    private ThemeOverrideRowViewModel Owned(ThemeOverrideRowViewModel row) =>
        new(row.Label, row.Path, row.Kind, row.Description, Apply) { PersonalizeOwns = true };

    [ObservableProperty]
    private bool _showPersonalizeNote = true;

    private bool IsGlobalAccent(ThemeOverrideRowViewModel row) => Scope == ThemeOverrideScope.Global && row.Path == "action.primary";

    private void Apply(ThemeOverrideRowViewModel row)
    {
        string text = row.ValueText.Trim();

        bool incompleteHex = row.IsColor && text.StartsWith('#') && text.Length is not (7 or 9);
        if (text.Length > 0 && (incompleteHex || !ThemeService.IsValidOverride(row.Path, text)))
        {
            row.IsInvalid = true;
            return;
        }

        row.IsInvalid = false;
        if (IsGlobalAccent(row))
        {
            _setGlobalAccent(text.Length == 0 ? null : text);
            Refresh();
            return;
        }

        _service.SetOverride(Scope, row.Path, text.Length == 0 ? null : text);
    }

    [RelayCommand]
    private void ResetScope()
    {
        if (Scope == ThemeOverrideScope.Global && !string.IsNullOrEmpty(_getGlobalAccent()))
        {
            _setGlobalAccent(null);
        }

        _service.ResetOverrides(Scope);
        Refresh();
    }

    public void Refresh()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            var current = _service.Current;
            int count = 0;
            foreach (var row in Rows)
            {
                string? value = IsGlobalAccent(row) ? _getGlobalAccent() : _service.GetOverride(Scope, row.Path);
                if (!string.IsNullOrEmpty(value))
                {
                    count++;
                }

                if (!row.IsInvalid)
                {
                    row.Load(value, _service.ExplainToken(row.Path));
                }
            }

            foreach (var row in Rows)
            {
                row.IsShown = !(row.PersonalizeOwns && Scope == ThemeOverrideScope.Global);
            }

            ShowPersonalizeNote = Scope == ThemeOverrideScope.Global;
            HasOverridesInScope = count > 0;
            ScopeSummary = count switch
            {
                0 => Scope == ThemeOverrideScope.Global ? "Nothing changed for all themes." : "Nothing changed here.",
                1 => "1 value changed.",
                _ => $"{count} values changed.",
            };

            BoostContrast = _service.GetBoostContrast();
            EffectQualityText = _service.GetEffectQuality().ToString();
            AllowThemeLayouts = _service.GetAllowThemeLayouts();
            HasLayoutAdjustments = _service.CountLayoutPatches() > 0;

            var screens = _service.ActiveThemeLayoutScreens;
            LayoutSummary = screens.Count == 0
                ? "This theme does not rearrange any screen."
                : (AllowThemeLayouts ? "This theme rearranges " : "This theme can rearrange ") + string.Join(", ", screens.OrderBy(s => s, StringComparer.OrdinalIgnoreCase)) + ".";

            Notes.Clear();
            foreach (var note in _service.GetActiveDiagnostics().Where(d => d.Severity != ThemeDiagnosticSeverity.Information).Select(d => d.Message).Distinct())
            {
                Notes.Add(note);
            }

            HasNotes = Notes.Count > 0;
        }
        finally
        {
            _refreshing = false;
        }
    }

    public static string DescribeSource(ThemeValueSource? source) => source switch
    {
        ThemeValueSource.FamilyAuthored or ThemeValueSource.VariantAuthored => "From the theme",
        ThemeValueSource.Derived => "Worked out from the theme",
        ThemeValueSource.UserGlobal => "Your setting for all themes",
        ThemeValueSource.UserFamily => "Your setting for this theme",
        ThemeValueSource.UserVariant => "Your setting for this variant",
        ThemeValueSource.UserComponent => "Your setting for this control",
        ThemeValueSource.Accessibility => "Raised by Boost contrast",
        ThemeValueSource.TrueBlack => "True black",
        ThemeValueSource.BuiltInFallback => "Built-in default",
        _ => string.Empty,
    };
}
