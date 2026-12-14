using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Paperbunkr.App.Views.Preferences;

public partial class ChipListEditor : UserControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<ChipListEditor, string?>(nameof(Text), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    private bool _updating;

    public ChipListEditor()
    {
        InitializeComponent();
        Chips.ItemsSource = Items;
    }

    public ObservableCollection<string> Items { get; } = new();

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty && !_updating)
        {
            Items.Clear();
            foreach (var line in (Text ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                Items.Add(line);
            }
        }
    }

    private void Commit()
    {
        _updating = true;
        Text = string.Join("\n", Items);
        _updating = false;
    }

    private void OnEntryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Entry.Text is not { } text || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string value = text.Trim();
        if (!Items.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            Items.Add(value);
            Commit();
        }

        Entry.Text = string.Empty;
        e.Handled = true;
    }

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string value })
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Items.Remove(value);
            Commit();
        });
    }
}
