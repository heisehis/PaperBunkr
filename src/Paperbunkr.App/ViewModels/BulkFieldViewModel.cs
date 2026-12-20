using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class BulkFieldViewModel : ObservableObject
{
    public BulkFieldDescriptor Descriptor { get; }

    public BulkFieldViewModel(BulkFieldDescriptor descriptor)
    {
        Descriptor = descriptor;
    }

    public string Label => Descriptor.Label;

    public string Caption => Label.ToUpperInvariant();
    public bool IsTextKind => Descriptor.Kind == FieldKind.Text;

    public Symbol IconGlyph => Label switch
    {
        "Number" or "Alternate Number" or "Count" or "Alternate Count" => Symbol.NumberSymbol,
        "Volume" => Symbol.BookNumber,
        "Title" => Symbol.TextAlignLeft,
        "Alternate Series" => Symbol.BookmarkMultiple,
        "Series Group" => Symbol.Layer,
        "Story Arc" => Symbol.BookOpen,
        "Genre" => Symbol.Tag,
        "Tags" => Symbol.TagMultiple,
        "Content Type" or "Status" or "Reading Status" => Symbol.Options,
        "Publisher" or "Imprint" => Symbol.Building,
        "Format" => Symbol.LayoutColumnTwo,
        "Book Age" or "Year" or "Month" or "Day" => Symbol.Calendar,
        "Age Rating" => Symbol.ShieldError,
        "Language (ISO)" => Symbol.Translate,
        "Color Mode" => Symbol.ColorBackground,
        "My Rating" or "Community Rating" => Symbol.Star,
        "Writer" => Symbol.PenSparkle,
        "Penciller" => Symbol.PersonEdit,
        "Inker" => Symbol.InkingTool,
        "Colorist" => Symbol.PaintBrush,
        "Editor" => Symbol.PersonBoard,
        "Cover Artist" => Symbol.Image,
        "Translator" => Symbol.Translate,
        "Letterer" => Symbol.Highlight,
        "Main Character or Team" => Symbol.PersonStar,
        "Characters" => Symbol.People,
        "Teams" => Symbol.PeopleTeam,
        "Locations" or "Web" => Symbol.Globe,
        "Scan Information" => Symbol.Document,
        "Summary" or "Notes" => Symbol.TextAlignLeft,
        "Review" => Symbol.Edit,
        _ => Symbol.Circle,
    };

    private IReadOnlyList<string> _vocab = [];

    public void SetVocabulary(IReadOnlyList<string> vocab)
    {
        _vocab = vocab;
        OnPropertyChanged(nameof(AutocompleteOptions));
        OnPropertyChanged(nameof(HasAutocomplete));
        OnPropertyChanged(nameof(IsPlainTextKind));
    }

    public bool HasAutocomplete => AutocompleteOptions.Count > 0;

    public bool IsPlainTextKind => IsTextKind && !HasAutocomplete;

    public IReadOnlyList<string> AutocompleteOptions =>
        (Descriptor.Autocomplete ?? []).Count == 0 && _vocab.Count == 0
            ? []
            : (Descriptor.Autocomplete ?? [])
                .Concat(_vocab)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
                .ToArray();

    public bool IsBooleanKind => Descriptor.Kind == FieldKind.Boolean;
    public bool IsRatingKind => Descriptor.Kind == FieldKind.Rating;
    public bool IsEnumKind => Descriptor.Kind == FieldKind.Enum;

    public bool IsNumericKind => Descriptor.Kind == FieldKind.Numeric;

    public bool IsNumericSpinnerKind => IsNumericKind && !Descriptor.NumericAllowsText;

    public bool IsNumericTextKind => IsNumericKind && Descriptor.NumericAllowsText;

    public decimal NumericMin => Descriptor.NumericMin;
    public decimal NumericMax => Descriptor.NumericMax ?? decimal.MaxValue;
    public int NumericMinInt => Descriptor.NumericMin;
    public int NumericMaxInt => Descriptor.NumericMax ?? int.MaxValue;

    public IReadOnlyList<string> Options => Descriptor.Options ?? [];

    public IReadOnlyList<string> TokenOptions => TemplateTokenCatalog.Names;

    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private bool _isStaged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRowShown))]
    private bool _isRowVisible = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRowShown))]
    private bool _matchesFilter = true;

    public bool IsRowShown => IsRowVisible && MatchesFilter;

    internal HashSet<string> OriginalTokens { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    partial void OnValueChanged(string value)
    {
        IsStaged = true;
        OnPropertyChanged(nameof(BoolValue));
        OnPropertyChanged(nameof(Star1));
        OnPropertyChanged(nameof(Star2));
        OnPropertyChanged(nameof(Star3));
        OnPropertyChanged(nameof(Star4));
        OnPropertyChanged(nameof(Star5));
    }

    public bool BoolValue
    {
        get => Value == "true";
        set => Value = value ? "true" : "false";
    }

    public bool Star1 => RatingAtLeast(1);
    public bool Star2 => RatingAtLeast(2);
    public bool Star3 => RatingAtLeast(3);
    public bool Star4 => RatingAtLeast(4);
    public bool Star5 => RatingAtLeast(5);

    private bool RatingAtLeast(int star) => int.TryParse(Value, out int rating) && rating >= star;

    private static string ToggleStar(string currentValue, int star) =>
        int.TryParse(currentValue, out int rating) && rating == star ? string.Empty : star.ToString();

    [RelayCommand] private void SetStar1() => Value = ToggleStar(Value, 1);
    [RelayCommand] private void SetStar2() => Value = ToggleStar(Value, 2);
    [RelayCommand] private void SetStar3() => Value = ToggleStar(Value, 3);
    [RelayCommand] private void SetStar4() => Value = ToggleStar(Value, 4);
    [RelayCommand] private void SetStar5() => Value = ToggleStar(Value, 5);

    [RelayCommand] private void SetValue(string value) => Value = value;

    [RelayCommand] private void InsertToken(string token) => Value += "{" + token + "}";
}
