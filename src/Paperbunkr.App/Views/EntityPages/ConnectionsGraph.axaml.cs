using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels.EntityPages;

namespace Paperbunkr.App.Views.EntityPages;

public partial class ConnectionsGraph : UserControl
{
    private const double CenterSize = 96;
    private const int MaxNodes = 12;

    public static readonly StyledProperty<IReadOnlyList<GraphNode>?> NodesProperty =
        AvaloniaProperty.Register<ConnectionsGraph, IReadOnlyList<GraphNode>?>(nameof(Nodes));

    public static readonly StyledProperty<GraphNode?> SelectedProperty =
        AvaloniaProperty.Register<ConnectionsGraph, GraphNode?>(nameof(Selected));

    public static readonly StyledProperty<ICommand?> SelectCommandProperty =
        AvaloniaProperty.Register<ConnectionsGraph, ICommand?>(nameof(SelectCommand));

    public static readonly StyledProperty<string?> CenterImageProperty =
        AvaloniaProperty.Register<ConnectionsGraph, string?>(nameof(CenterImage));

    public static readonly StyledProperty<string?> CenterInitialsProperty =
        AvaloniaProperty.Register<ConnectionsGraph, string?>(nameof(CenterInitials));

    private readonly List<(GraphNode Node, Button Button, Path Edge)> _drawn = new();

    public ConnectionsGraph()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Draw(false);
    }

    public IReadOnlyList<GraphNode>? Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public GraphNode? Selected
    {
        get => GetValue(SelectedProperty);
        set => SetValue(SelectedProperty, value);
    }

    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public string? CenterImage
    {
        get => GetValue(CenterImageProperty);
        set => SetValue(CenterImageProperty, value);
    }

    public string? CenterInitials
    {
        get => GetValue(CenterInitialsProperty);
        set => SetValue(CenterInitialsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NodesProperty || change.Property == CenterImageProperty || change.Property == CenterInitialsProperty) Draw(true);
        if (change.Property == SelectedProperty) MarkSelection();
    }

    private void Draw(bool animate)
    {
        if (Surface is null) return;
        Surface.Children.Clear();
        _drawn.Clear();
        var nodes = (Nodes ?? Array.Empty<GraphNode>()).Take(MaxNodes).ToList();
        double width = Bounds.Width, height = Bounds.Height;
        if (width < 120 || height < 120) return;
        var center = new Point(width / 2, height / 2);
        int max = Math.Max(1, nodes.Count == 0 ? 1 : nodes.Max(n => n.Shared));
        var buttons = new List<Control>();

        for (int index = 0; index < nodes.Count; index++)
        {
            var node = nodes[index];
            double weight = nodes.All(n => n.Shared == nodes[0].Shared) ? 0.4 : (double)node.Shared / max;
            double angle = -Math.PI / 2 + index * 2 * Math.PI / nodes.Count;
            double radiusX = (width / 2 - 72) * (1 - 0.22 * weight), radiusY = (height / 2 - 48) * (1 - 0.18 * weight);
            var point = new Point(center.X + Math.Cos(angle) * radiusX, center.Y + Math.Sin(angle) * radiusY);
            var edge = new Path
            {
                Data = new LineGeometry(center, point),
                StrokeThickness = 1 + weight * 6,
            };
            edge.Classes.Add("graphEdge");
            if (node.Relation == GraphRelation.Ally) edge.Classes.Add("ally");
            if (node.Relation == GraphRelation.Enemy) edge.Classes.Add("enemy");
            Surface.Children.Add(edge);

            double size = 40 + weight * 24;
            var button = new Button
            {
                Content = Face(node.Tile.ImagePath, node.Tile.Initials, size, node.Tile.Name),
                Command = SelectCommand,
                CommandParameter = node,
                Width = 112,
                DataContext = node.Tile,
            };
            button.Classes.Add("graphNode");
            Avalonia.Automation.AutomationProperties.SetName(button, $"{node.Tile.Name}, {node.Tile.Caption}");
            ToolTip.SetTip(button, node.Tile.Name);
            Canvas.SetLeft(button, point.X - 56);
            Canvas.SetTop(button, point.Y - size / 2 - 4);
            buttons.Add(button);
            _drawn.Add((node, button, edge));
        }

        foreach (var button in buttons) Surface.Children.Add(button);
        var self = Face(CenterImage, CenterInitials ?? string.Empty, CenterSize, null);
        self.Classes.Add("graphCenter");
        Canvas.SetLeft(self, center.X - CenterSize / 2);
        Canvas.SetTop(self, center.Y - CenterSize / 2);
        Surface.Children.Add(self);
        MarkSelection();
        if (animate && MotionPolicy.AllowsMotion(MotionRole.Reveal)) FadeIn();
    }

    private static Control Face(string? path, string initials, double size, string? caption)
    {
        var panel = new Panel();
        var monogram = new TextBlock { Text = initials, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        monogram.Classes.Add("pbTextTitle");
        monogram.Classes.Add("entityMonogram");
        monogram.IsVisible = path is null;
        panel.Children.Add(monogram);
        var image = new Image { Stretch = Stretch.UniformToFill };
        AsyncEntityImage.SetPath(image, path);
        panel.Children.Add(image);
        var ring = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), ClipToBounds = true, Child = panel, HorizontalAlignment = HorizontalAlignment.Center };
        ring.Classes.Add("graphFace");
        if (caption is null) return ring;
        var label = new TextBlock { Text = caption, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        label.Classes.Add("pbTextCaption");
        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(ring);
        stack.Children.Add(label);
        return stack;
    }

    private void MarkSelection()
    {
        foreach (var (node, button, edge) in _drawn)
        {
            bool selected = Selected is not null && node.Tile.Id == Selected.Tile.Id && node.Tile.Kind == Selected.Tile.Kind;
            button.Classes.Set("selected", selected);
            edge.Classes.Set("selected", selected);
        }
    }

    private void FadeIn()
    {
        var animation = new Animation
        {
            Duration = MotionTokens.Get(MotionRole.Travel).Fade,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1d) } },
            },
        };
        _ = animation.RunAsync(Surface);
    }
}
