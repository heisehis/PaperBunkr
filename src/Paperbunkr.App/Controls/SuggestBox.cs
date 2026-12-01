using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Paperbunkr.App.Controls;

public class SuggestBox : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<SuggestBox, string?>(
            nameof(Text), defaultValue: string.Empty, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<IEnumerable<string>?> SuggestionsProperty =
        AvaloniaProperty.Register<SuggestBox, IEnumerable<string>?>(nameof(Suggestions));

    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<SuggestBox, string?>(nameof(Watermark));

    public static readonly StyledProperty<bool> IsMultiValueProperty =
        AvaloniaProperty.Register<SuggestBox, bool>(nameof(IsMultiValue));

    public static readonly StyledProperty<bool> IsStrictProperty =
        AvaloniaProperty.Register<SuggestBox, bool>(nameof(IsStrict));

    public static readonly StyledProperty<bool> IsDropDownOpenProperty =
        AvaloniaProperty.Register<SuggestBox, bool>(nameof(IsDropDownOpen));

    public static readonly DirectProperty<SuggestBox, bool> HasFilteredItemsProperty =
        AvaloniaProperty.RegisterDirect<SuggestBox, bool>(nameof(HasFilteredItems), o => o._hasFilteredItems);

    private const int MaxRows = 60;

    private TextBox? _textBox;
    private Button? _button;
    private Popup? _popup;
    private ListBox? _list;
    private bool _syncingText;
    private bool _hasFilteredItems;

    public ObservableCollection<string> FilteredItems { get; } = new();

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IEnumerable<string>? Suggestions
    {
        get => GetValue(SuggestionsProperty);
        set => SetValue(SuggestionsProperty, value);
    }

    public string? Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public bool IsMultiValue
    {
        get => GetValue(IsMultiValueProperty);
        set => SetValue(IsMultiValueProperty, value);
    }

    public bool IsStrict
    {
        get => GetValue(IsStrictProperty);
        set => SetValue(IsStrictProperty, value);
    }

    public bool IsDropDownOpen
    {
        get => GetValue(IsDropDownOpenProperty);
        set => SetValue(IsDropDownOpenProperty, value);
    }

    public bool HasFilteredItems => _hasFilteredItems;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        Detach();

        _textBox = e.NameScope.Find<TextBox>("PART_TextBox");
        _button = e.NameScope.Find<Button>("PART_DropDownButton");
        _popup = e.NameScope.Find<Popup>("PART_Popup");
        _list = e.NameScope.Find<ListBox>("PART_Items");

        if (_textBox is not null)
        {
            _textBox.Text = Text;
            _textBox.TextChanged += OnTextBoxTextChanged;
            _textBox.KeyDown += OnTextBoxKeyDown;
            _textBox.GotFocus += OnTextBoxGotFocus;
        }

        if (_button is not null)
        {
            _button.Click += OnButtonClick;
        }

        if (_popup is not null)
        {
            _popup.Closed += OnPopupClosed;
        }

        if (_list is not null)
        {
            _list.PointerReleased += OnListPointerReleased;
            _list.KeyDown += OnListKeyDown;
        }
    }

    private void Detach()
    {
        if (_textBox is not null)
        {
            _textBox.TextChanged -= OnTextBoxTextChanged;
            _textBox.KeyDown -= OnTextBoxKeyDown;
            _textBox.GotFocus -= OnTextBoxGotFocus;
        }

        if (_button is not null)
        {
            _button.Click -= OnButtonClick;
        }

        if (_popup is not null)
        {
            _popup.Closed -= OnPopupClosed;
        }

        if (_list is not null)
        {
            _list.PointerReleased -= OnListPointerReleased;
            _list.KeyDown -= OnListKeyDown;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty && !_syncingText && _textBox is not null)
        {
            _syncingText = true;
            _textBox.Text = Text;
            _syncingText = false;
        }
        else if (change.Property == SuggestionsProperty && IsDropDownOpen)
        {
            Repopulate();
        }
    }

    private void OnTextBoxTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_syncingText)
        {
            return;
        }

        _syncingText = true;
        SetCurrentValue(TextProperty, _textBox?.Text);
        _syncingText = false;

        if (!IsStrict && _textBox?.IsFocused == true)
        {
            SetCurrentValue(IsDropDownOpenProperty, true);
            Repopulate();
        }
    }

    private void OnTextBoxGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (IsStrict && e.NavigationMethod == NavigationMethod.Pointer)
        {
            SetCurrentValue(IsDropDownOpenProperty, true);
            Repopulate();
        }
    }

    private void OnTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                if (!IsDropDownOpen)
                {
                    if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt))
                    {
                        break;
                    }

                    SetCurrentValue(IsDropDownOpenProperty, true);
                    Repopulate();
                }

                _list?.Focus();
                if (_list is not null && _list.ItemCount > 0)
                {
                    _list.SelectedIndex = 0;
                }

                e.Handled = true;
                break;

            case Key.Escape:
                if (IsDropDownOpen)
                {
                    SetCurrentValue(IsDropDownOpenProperty, false);
                    e.Handled = true;
                }

                break;

            case Key.Enter:
            case Key.Space when IsStrict:
                if (IsDropDownOpen)
                {
                    if (e.Key == Key.Enter)
                    {
                        SetCurrentValue(IsDropDownOpenProperty, false);
                        e.Handled = true;
                    }
                }
                else if (IsStrict)
                {
                    SetCurrentValue(IsDropDownOpenProperty, true);
                    Repopulate();
                    e.Handled = true;
                }

                break;
        }
    }

    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        bool open = !IsDropDownOpen;
        SetCurrentValue(IsDropDownOpenProperty, open);
        if (open)
        {
            Repopulate();
        }
    }

    private void OnPopupClosed(object? sender, EventArgs e)
    {
        SetCurrentValue(IsDropDownOpenProperty, false);
    }

    private void OnListPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_list?.SelectedItem is string picked)
        {
            Commit(picked);
            e.Handled = true;
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _list?.SelectedItem is string picked)
        {
            Commit(picked);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
            _textBox?.Focus();
            e.Handled = true;
        }
    }

    private void Commit(string picked)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!this.IsAttachedToVisualTree())
            {
                return;
            }

            string next = IsMultiValue ? SpliceMultiValue(Text, picked) : picked;

            _syncingText = true;
            SetCurrentValue(TextProperty, next);
            if (_textBox is not null)
            {
                _textBox.Text = next;
                _textBox.CaretIndex = next.Length;
            }

            _syncingText = false;

            SetCurrentValue(IsDropDownOpenProperty, false);
            _textBox?.Focus();
        });
    }

    internal static string SpliceMultiValue(string? current, string picked)
    {
        current ??= string.Empty;
        int comma = current.LastIndexOf(',');
        string prefix = comma < 0 ? string.Empty : current[..(comma + 1)] + " ";
        return $"{prefix}{picked.Trim()}, ";
    }

    internal static List<string> FilterSuggestions(IEnumerable<string>? suggestions, string? text, bool isStrict, bool multiValue, int maxRows)
    {
        var source = suggestions ?? Array.Empty<string>();

        IEnumerable<string> matches;
        if (isStrict)
        {
            matches = source;
        }
        else
        {
            string filter = CurrentSegment(text, multiValue);
            matches = filter.Length == 0
                ? source
                : source.Where(s => s?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true);
        }

        return matches
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxRows)
            .ToList();
    }

    private void Repopulate()
    {
        var wanted = FilterSuggestions(Suggestions, Text, IsStrict, IsMultiValue, MaxRows);

        FilteredItems.Clear();
        foreach (string s in wanted)
        {
            FilteredItems.Add(s);
        }

        bool has = FilteredItems.Count > 0;
        SetAndRaise(HasFilteredItemsProperty, ref _hasFilteredItems, has);

        if (!has && !IsStrict)
        {
            SetCurrentValue(IsDropDownOpenProperty, false);
        }
    }

    internal static string CurrentSegment(string? text, bool multiValue)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (!multiValue)
        {
            return text.Trim();
        }

        int comma = text.LastIndexOf(',');
        return (comma < 0 ? text : text[(comma + 1)..]).Trim();
    }
}
