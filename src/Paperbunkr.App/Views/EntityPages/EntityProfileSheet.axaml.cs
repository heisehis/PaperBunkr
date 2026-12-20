using System;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.EntityPages;

public partial class EntityProfileSheet : UserControl
{
    public static readonly StyledProperty<EntityProfileSheetModel> SheetProperty =
        AvaloniaProperty.Register<EntityProfileSheet, EntityProfileSheetModel>(nameof(Sheet), EntityProfileSheetModel.Empty);

    public EntityProfileSheet()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => UpdateSheet();
        AttachedToVisualTree += (_, _) => UpdateSheet();
        SizeChanged += (_, _) => UpdateColumns();
        UpdateSheet();
    }

    public EntityProfileSheetModel Sheet
    {
        get => GetValue(SheetProperty);
        set => SetValue(SheetProperty, value);
    }

    private void UpdateSheet()
    {
        if (DataContext is MetadataEntityDetailScreenViewModel model)
        {
            model.RefreshProfileSheet();
            Sheet = model.ProfileSheet;
            if (_observed != model)
            {
                if (_observed is not null) _observed.PropertyChanged -= OnModelChanged;
                _observed = model;
                _observed.PropertyChanged += OnModelChanged;
            }
        }
        else
        {
            if (_observed is not null) _observed.PropertyChanged -= OnModelChanged;
            _observed = null;
            Sheet = EntityProfileSheetModel.Empty;
        }
        UpdateColumns();
    }

    private MetadataEntityDetailScreenViewModel? _observed;

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_observed is null) return;
        if (e.PropertyName == nameof(MetadataEntityDetailScreenViewModel.ProfileSheet))
        {
            Sheet = _observed.ProfileSheet;
            UpdateColumns();
        }
        else if (e.PropertyName is nameof(MetadataEntityDetailScreenViewModel.IsLoading)
            or nameof(MetadataEntityDetailScreenViewModel.IsVerseDbBusy)
            or nameof(MetadataEntityDetailScreenViewModel.ProfileNote)
            or nameof(MetadataEntityDetailScreenViewModel.ErrorMessage)
            or nameof(MetadataEntityDetailScreenViewModel.BioHidden)
            or nameof(MetadataEntityDetailScreenViewModel.Description)
            or nameof(MetadataEntityDetailScreenViewModel.AliasLabel))
            _observed.RefreshProfileSheet();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_observed is not null) _observed.PropertyChanged -= OnModelChanged;
        _observed = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateColumns()
    {
        bool narrow = Bounds.Width < 680 || !Sheet.HasRightColumn;
        SheetColumns.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "*,1.2*");
        Grid.SetColumn(RightColumn, narrow ? 0 : 1);
        Grid.SetRow(RightColumn, narrow ? 1 : 0);
        Grid.SetRow(SourceAwareCard, narrow && Sheet.HasRightColumn ? 2 : 1);
        Grid.SetColumnSpan(SourceAwareCard, narrow ? 1 : 2);
    }
}

public sealed class EntityProfileFactGrid : Panel
{
    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<EntityProfileFactGrid, int>(nameof(MaxColumns), 3);
    public static readonly StyledProperty<double> MinimumColumnWidthProperty =
        AvaloniaProperty.Register<EntityProfileFactGrid, double>(nameof(MinimumColumnWidth), 128);

    static EntityProfileFactGrid() => AffectsMeasure<EntityProfileFactGrid>(MaxColumnsProperty, MinimumColumnWidthProperty);

    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double MinimumColumnWidth { get => GetValue(MinimumColumnWidthProperty); set => SetValue(MinimumColumnWidthProperty, value); }

    private int ColumnsFor(double width) => double.IsFinite(width)
        ? Math.Clamp((int)((width + 8) / (Math.Max(1, MinimumColumnWidth) + 8)), 1, Math.Max(1, MaxColumns))
        : Math.Max(1, MaxColumns);

    protected override Size MeasureOverride(Size availableSize)
    {
        int columns = ColumnsFor(availableSize.Width);
        double width = double.IsFinite(availableSize.Width) ? Math.Max(0, (availableSize.Width - 8 * (columns - 1)) / columns) : MinimumColumnWidth;
        double height = 0;
        double rowHeight = 0;
        int index = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            if (index > 0 && index % columns == 0) { height += rowHeight + 12; rowHeight = 0; }
            child.Measure(new Size(width, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            index++;
        }
        return new Size(index == 0 ? 0 : Math.Min(columns, index) * width + 8 * (Math.Min(columns, index) - 1), height + rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnsFor(finalSize.Width);
        double width = Math.Max(0, (finalSize.Width - 8 * (columns - 1)) / columns);
        double y = 0;
        double rowHeight = 0;
        int index = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            if (index > 0 && index % columns == 0) { y += rowHeight + 12; rowHeight = 0; }
            child.Arrange(new Rect((index % columns) * (width + 8), y, width, child.DesiredSize.Height));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            index++;
        }
        return finalSize;
    }
}
