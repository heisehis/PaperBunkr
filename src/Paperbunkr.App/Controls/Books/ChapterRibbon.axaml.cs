using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Paperbunkr.App.Controls.Books;

public partial class ChapterRibbon : UserControl
{
    public static readonly StyledProperty<IEnumerable?> SegmentsProperty =
        AvaloniaProperty.Register<ChapterRibbon, IEnumerable?>(nameof(Segments));

    public static readonly StyledProperty<string?> CaptionProperty =
        AvaloniaProperty.Register<ChapterRibbon, string?>(nameof(Caption));

    public static readonly StyledProperty<ICommand?> OpenCommandProperty =
        AvaloniaProperty.Register<ChapterRibbon, ICommand?>(nameof(OpenCommand));

    public static readonly StyledProperty<ICommand?> FlagCommandProperty =
        AvaloniaProperty.Register<ChapterRibbon, ICommand?>(nameof(FlagCommand));

    public ChapterRibbon() => InitializeComponent();

    public ICommand? FlagCommand
    {
        get => GetValue(FlagCommandProperty);
        set => SetValue(FlagCommandProperty, value);
    }

    public IEnumerable? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public string? Caption
    {
        get => GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }
}
