using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.Views.Preferences;

public partial class SettingsTabStrip : UserControl
{
    public static readonly StyledProperty<SettingsTabs?> TabsProperty =
        AvaloniaProperty.Register<SettingsTabStrip, SettingsTabs?>(nameof(Tabs));

    private SettingsTabs? _hooked;
    private bool _syncing;

    public SettingsTabs? Tabs
    {
        get => GetValue(TabsProperty);
        set => SetValue(TabsProperty, value);
    }

    public SettingsTabStrip()
    {
        InitializeComponent();
        Strip.SelectionChanged += OnStripSelectionChanged;
    }

    private TabStrip Strip => this.FindControl<TabStrip>("PART_Strip")!;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TabsProperty)
        {
            return;
        }

        if (_hooked is not null)
        {
            _hooked.PropertyChanged -= OnTabsPropertyChanged;
        }

        _hooked = Tabs;
        if (_hooked is not null)
        {
            _hooked.PropertyChanged += OnTabsPropertyChanged;
        }

        PushModelSelection(setItems: true);
    }

    private void OnTabsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsTabs.Selected) && !ReferenceEquals(Strip.SelectedItem, _hooked?.Selected))
        {
            PushModelSelection(setItems: false);
        }
    }

    private void PushModelSelection(bool setItems)
    {
        _syncing = true;
        try
        {
            if (setItems)
            {
                Strip.ItemsSource = _hooked?.Items;
            }

            Strip.SelectedItem = _hooked?.Selected;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnStripSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && _hooked is not null && Strip.SelectedItem is SettingsTabItem item)
        {
            _hooked.Select(item.Key);
        }
    }
}
