using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Avalonia.Threading;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;
using SkiaSharp;

namespace Paperbunkr.App.Views.Preferences;

public sealed class PreferencePreview : Border
{
    public static readonly StyledProperty<string?> KindProperty =
        AvaloniaProperty.Register<PreferencePreview, string?>(nameof(Kind));

    private PreferencesScreenViewModel? _vm;
    private bool _pending;
    private Control? _pagesPanel;

    public PreferencePreview()
    {
        Classes.Add("card");
        Padding = new Thickness(0);
        ClipToBounds = true;
        MinHeight = 120;
    }

    public string? Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Attach();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmChanged;
            _vm = null;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
        {
            Rebuild();
        }
    }

    private void Attach()
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnVmChanged;
        }

        _vm = DataContext as PreferencesScreenViewModel;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnVmChanged;
        }

        Rebuild();
    }

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_pending)
        {
            return;
        }

        _pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            Rebuild();
        }, DispatcherPriority.Background);
    }

    private object? Raw(string name) => _vm?.GetType().GetProperty(name)?.GetValue(_vm);

    private bool Flag(string name, bool fallback = false) => Raw(name) is bool b ? b : fallback;

    private double Num(string name, double fallback = 0)
    {
        try
        {
            return Raw(name) is { } v ? Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture) : fallback;
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    private string Txt(string name, string fallback = "") => Raw(name)?.ToString() ?? fallback;

    private IBrush Br(string key) => this.TryFindResource(key, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    private TextBlock Label(string text, double size = 11, bool muted = true, FontWeight weight = FontWeight.Normal) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = Br(muted ? "PbTextMutedBrush" : "PbTextBrush"),
        TextWrapping = TextWrapping.Wrap,
    };

    private Border Chip(string text) => new()
    {
        Padding = new Thickness(8, 2),
        Margin = new Thickness(0, 0, 6, 6),
        CornerRadius = new CornerRadius(7),
        Background = Br("PbSurface1Brush"),
        BorderBrush = Br("PbBorderBrush"),
        BorderThickness = new Thickness(1),
        Child = Label(text, 11),
    };

    private static Border PageArt(double w, double h, string? frame = null) => new()
    {
        Width = w,
        Height = h,
        Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#D6BF8A"), 0), new GradientStop(Color.Parse("#B0654A"), 1) },
        },
        BorderBrush = frame == "PaperEdge" ? new SolidColorBrush(Color.Parse("#66FFFFFF")) : null,
        BorderThickness = frame == "PaperEdge" ? new Thickness(1) : new Thickness(0),
        BoxShadow = frame == "SoftShadow" ? BoxShadows.Parse("0 8 20 0 #88000000") : default,
    };

    private Control Section(string title, Control body)
    {
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 10,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 1.2,
            Foreground = Br("PbTextMutedBrush"),
        });
        panel.Children.Add(body);
        return panel;
    }

    private void Rebuild()
    {
        _pagesPanel = null;
        Child = _vm is null ? null : Kind switch
        {
            "covers" => BuildCovers(),
            "home" => BuildHome(),
            "rpages" => BuildReaderPages(),
            "rcontrols" => BuildReaderControls(),
            "rimage" => BuildReaderImage(),
            "rcomfort" => BuildReaderComfort(),
            _ => null,
        };
    }

    private Control BuildCovers()
    {
        var root = new StackPanel { Spacing = 0 };
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(14, 14, 14, 8) };
        bool spine = Flag("BindingSpine", true);
        bool progress = Flag("ProgressRing", true);
        bool check = Flag("ShowSelectionCheckbox", true);
        bool mosaic = Flag("ReadingListMosaic", true);
        for (int i = 0; i < 6; i++)
        {
            var cover = new Panel { Margin = new Thickness(0, 0, 8, 8), Height = 120 };
            var hue = Color.FromRgb((byte)(80 + i * 22), (byte)(60 + i * 12), (byte)(110 - i * 9));
            if (mosaic && i == 3)
            {
                var m = new UniformGrid { Columns = 2, Rows = 2 };
                for (int k = 0; k < 4; k++)
                {
                    m.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb((byte)(70 + k * 30), (byte)(60 + k * 10), 120)), Margin = new Thickness(1) });
                }

                cover.Children.Add(new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = m });
            }
            else
            {
                cover.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(hue) });
                if (spine)
                {
                    cover.Children.Add(new Border
                    {
                        Width = 7,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        CornerRadius = new CornerRadius(6, 0, 0, 6),
                        Background = new LinearGradientBrush
                        {
                            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                            GradientStops = { new GradientStop(Color.Parse("#88000000"), 0), new GradientStop(Colors.Transparent, 1) },
                        },
                    });
                }

                if (progress && i < 2)
                {
                    cover.Children.Add(new Border
                    {
                        Height = 5,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = i == 0 ? 40 : 80,
                        Background = Br("PbBadgeBrush"),
                    });
                }
            }

            if (check)
            {
                cover.Children.Add(new Border
                {
                    Width = 16,
                    Height = 16,
                    Margin = new Thickness(6),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = new CornerRadius(5),
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1.5),
                    Background = new SolidColorBrush(Color.Parse("#59000000")),
                });
            }

            grid.Children.Add(cover);
        }

        root.Children.Add(Section("COVERS", grid));
        var chips = new WrapPanel();
        bool squircle = Txt("CollectionDotShapeText") == "Squircle";
        foreach (var (name, pct) in new[] { ("Favourites", 60), ("Manga", 25) })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(squircle ? 3 : 5),
                Background = Br("PbAccentBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.Children.Add(Label(name, 12, false));
            if (Flag("ShowCollectionProgress", true))
            {
                row.Children.Add(Label($"{pct}%", 11));
            }

            chips.Children.Add(new Border
            {
                Padding = new Thickness(8, 3),
                Margin = new Thickness(0, 0, 6, 6),
                CornerRadius = new CornerRadius(8),
                BorderBrush = Br("PbBorderBrush"),
                BorderThickness = new Thickness(1),
                Child = row,
            });
        }

        root.Children.Add(new Border { Margin = new Thickness(14, 0, 14, 8), Child = chips });
        var hero = new Border
        {
            Margin = new Thickness(14, 0, 14, 14),
            Height = 70,
            CornerRadius = new CornerRadius(12),
            Background = Flag("HeroBackdrop", true)
                ? new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.Parse("#B55A42"), 0), new GradientStop(Color.Parse("#3A1F5B"), 1) },
                }
                : Br("PbSurface1Brush"),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Margin = new Thickness(14, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = "SAGA", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                    new Border
                    {
                        Padding = new Thickness(10, 3),
                        CornerRadius = new CornerRadius(7),
                        Background = Flag("SeriesAccentColor", true) ? new SolidColorBrush(Color.Parse("#E0875B")) : Br("PbAccentBrush"),
                        Child = new TextBlock { Text = "Continue", FontWeight = FontWeight.Bold, Foreground = Brushes.Black },
                    },
                },
            },
        };
        root.Children.Add(hero);
        return root;
    }

    private Control BuildHome()
    {
        var root = new StackPanel { Margin = new Thickness(14), Spacing = 6 };
        root.Children.Add(Label("HOME, IN THIS ORDER", 10, true, FontWeight.Bold));
        root.Children.Add(HomeRow("Greeting and search", true));
        var sections = _vm?.HomePrefs?.Sections;
        if (sections is not null)
        {
            foreach (var section in sections)
            {
                root.Children.Add(HomeRow(section.Name, section.IsVisible));
            }
        }

        string density = Txt("DensityText", "Comfortable");
        double rowHeight = density switch { "Compact" => 24, "Spacious" => 42, _ => 32 };
        root.Children.Add(new Border { Height = 8 });
        root.Children.Add(Label($"DENSITY: {density.ToUpperInvariant()}", 10, true, FontWeight.Bold));
        foreach (var name in new[] { "Saga", "Bone", "Hellboy" })
        {
            root.Children.Add(new Border
            {
                Height = rowHeight,
                BorderBrush = Br("PbBorderBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, Foreground = Br("PbTextBrush"), FontSize = 12 },
            });
        }

        root.Children.Add(Label($"Motion: {Txt("MotionPreferenceText")}", 11));
        return root;
    }

    private Control HomeRow(string name, bool visible) => new Border
    {
        Height = 28,
        Padding = new Thickness(10, 0),
        CornerRadius = new CornerRadius(8),
        BorderBrush = Br("PbBorderBrush"),
        BorderThickness = new Thickness(1),
        Opacity = visible ? 1 : 0.35,
        Child = new TextBlock
        {
            Text = name,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Br("PbTextMutedBrush"),
            TextDecorations = visible ? null : TextDecorations.Strikethrough,
        },
    };

    private Control BuildReaderPages()
    {
        string fit = Txt("DefaultPageFitMode");
        bool dbl = Txt("DefaultPageLayoutMode") == "Double";
        string frame = Txt("ReaderPageFrameStyle");
        bool original = fit == "Original";
        bool wide = fit == "FitWidth";
        double h = original ? 80 : 150;
        var pages = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = wide ? VerticalAlignment.Top : VerticalAlignment.Center };
        double w = wide ? 150 : h * 2 / 3;
        pages.Children.Add(PageArt(w, wide ? 200 : h, frame));
        if (dbl)
        {
            pages.Children.Add(PageArt(w, wide ? 200 : h, frame));
        }

        _pagesPanel = pages;
        var viewport = new Border
        {
            Height = 170,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Background = Br("PbSurface1Brush"),
            BorderBrush = Br("PbBorderBrush"),
            BorderThickness = new Thickness(1),
            Child = pages,
        };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(viewport);
        var chips = new WrapPanel();
        chips.Children.Add(Chip(Txt("DefaultPageFitModeText")));
        chips.Children.Add(Chip(Txt("DefaultPageLayoutModeText")));
        chips.Children.Add(Chip(Txt("ReaderPageFrameStyleText")));
        chips.Children.Add(Chip(Flag("ReverseRtlNavigation") ? "Right to left" : "Left to right"));
        body.Children.Add(chips);
        var play = new Button { Content = $"Play {Txt("PageTransitionStyleText")} transition ({Num("PageTransitionDurationMs"):0} ms)", HorizontalAlignment = HorizontalAlignment.Left };
        play.Classes.Add("secondary");
        play.Classes.Add("sm");
        play.Click += (_, _) => PlayTransition();
        body.Children.Add(play);
        body.Children.Add(Label($"A book page runs about {Num("BookPageWordsMin"):0} to {Num("BookPageWordsMax"):0} words.", 11));
        return Section("READER PAGES", body);
    }

    private async void PlayTransition()
    {
        if (_pagesPanel is null || !Paperbunkr.App.Theming.Motion.MotionPolicy.AllowsMotion(Paperbunkr.App.Theming.Motion.MotionRole.Replace))
        {
            return;
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(Math.Max(100, Num("PageTransitionDurationMs", 260))),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.15) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1.0) } },
            },
        };
        await animation.RunAsync(_pagesPanel);
    }

    private Control BuildReaderControls()
    {
        var root = new StackPanel { Spacing = 0 };
        var zones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, HorizontalAlignment = HorizontalAlignment.Center };
        zones.Children.Add(ZonePicture("Paged", Raw("PagedTapZoneLayout") as TapZoneLayout? ?? TapZoneLayout.Default, Raw("PagedTapZoneInvert") as TapZoneInvert? ?? TapZoneInvert.None, false));
        zones.Children.Add(ZonePicture("Continuous", Raw("ContinuousTapZoneLayout") as TapZoneLayout? ?? TapZoneLayout.Default, Raw("ContinuousTapZoneInvert") as TapZoneInvert? ?? TapZoneInvert.None, true));
        root.Children.Add(Section("TAP ZONES", zones));
        var inputs = new StackPanel { Spacing = 4 };
        inputs.Children.Add(Label(Flag("GamepadEnabled") ? "Controller on: D-pad moves, A opens, B goes back, Y opens the context menu, bumpers switch tabs." : "Controller off.", 11));
        inputs.Children.Add(Label($"Mouse side buttons turn pages: {(Flag("ExtraMouseButtonsTurnPages") ? "on" : "off")} · Wheel speed {Num("MouseWheelSpeed"):0.0}x", 11));
        inputs.Children.Add(Label(Flag("GuidedViewOnOpen") ? "Guided view starts on: Next steps panel by panel." : $"Smart double-click zoom: {(Flag("SmartDoubleClickZoom") ? "on, zooms to the panel under the pointer" : "off, always 200%")}", 11));
        root.Children.Add(Section("INPUT", inputs));
        return root;
    }

    private Control ZonePicture(string title, TapZoneLayout layout, TapZoneInvert invert, bool continuous)
    {
        var holder = new Grid { Width = 150, Height = 200 };
        holder.Children.Add(PageArt(150, 200));
        holder.Children.Add(new TapZoneOverlay { Layout = layout, Invert = invert, IsContinuous = continuous, IsRightToLeft = Flag("ReverseRtlNavigation"), ShowFrame = true });
        var col = new StackPanel { Spacing = 6 };
        col.Children.Add(Label(title, 11));
        col.Children.Add(holder);
        return col;
    }

    private Control BuildReaderImage()
    {
        var sample = new AdjustedSample
        {
            Height = 190,
            Brightness = Num("DefaultBrightness"),
            Contrast = Num("DefaultContrast"),
            Saturation = Num("DefaultSaturation"),
            AutoLevels = Flag("DefaultAutoLevels"),
        };
        var mode = Raw("ImageBackgroundMode") is ImageBackgroundMode m ? m : ImageBackgroundMode.Auto;
        IBrush background = mode switch
        {
            ImageBackgroundMode.Color => TryColor(Txt("BackgroundColor")),
            ImageBackgroundMode.Texture => new SolidColorBrush(Color.Parse("#CBB98F")),
            ImageBackgroundMode.Ambient => new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#B55A42"), 0), new GradientStop(Color.Parse("#3A1F5B"), 1) },
            },
            _ => Br("PbSurface1Brush"),
        };
        double margin = Flag("PageMarginEnabled") ? Num("PageMarginPercentWidth") * 100 : 0;
        var canvas = new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Padding = new Thickness(Math.Clamp(margin, 0, 30)),
            Child = new Border { HorizontalAlignment = HorizontalAlignment.Center, Child = sample, Width = 130 },
        };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(canvas);
        var chips = new WrapPanel();
        chips.Children.Add(Chip(Flag("HighQualityPageDisplay") ? "High quality" : "Standard quality"));
        chips.Children.Add(Chip(Flag("AutoCropMargins") ? "Borders trimmed" : "Borders kept"));
        chips.Children.Add(Chip($"Gamma {Num("DefaultGamma"):0} · Sharpen {Num("DefaultSharpen"):0}"));
        body.Children.Add(chips);
        return Section("IMAGE", body);
    }

    private static IBrush TryColor(string text)
    {
        return Color.TryParse(text, out var c) ? new SolidColorBrush(c) : Brushes.WhiteSmoke;
    }

    private Control BuildReaderComfort()
    {
        var viewport = new Panel { Height = 170 };
        viewport.Children.Add(new Border { Background = Br("PbSurface1Brush"), CornerRadius = new CornerRadius(10) });
        viewport.Children.Add(new Border { Child = PageArt(100, 150, null), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        if (Flag("ReaderAutoHideChrome", true))
        {
            viewport.Children.Add(new Border
            {
                Margin = new Thickness(8),
                Height = 22,
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.Parse("#99000000")),
                Child = new TextBlock { Text = "  Saga #54 · fades after a few seconds", Foreground = Brushes.White, FontSize = 10, VerticalAlignment = VerticalAlignment.Center },
            });
        }

        if (Flag("ShowSessionHud", true))
        {
            viewport.Children.Add(new Border
            {
                Margin = new Thickness(8),
                Padding = new Thickness(8, 3),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.Parse("#A6000000")),
                Child = new TextBlock { Text = "12 min · 18 pages · about 9 min left", Foreground = Brushes.White, FontSize = 10 },
            });
        }

        if (Flag("WarmShiftEnabled"))
        {
            double strength = Math.Clamp(Num("WarmShiftStrength"), 0, 100);
            viewport.Children.Add(new Border
            {
                IsHitTestVisible = false,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb((byte)(25 + strength * 1.1), 255, (byte)(190 - strength), (byte)(150 - strength))),
            });
        }

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(viewport);
        body.Children.Add(Label(Flag("BreakNudgesEnabled") ? $"Rest your eyes: a reminder every {Num("BreakNudgeIntervalMinutes"):0} minutes of reading." : "Rest-your-eyes reminder is off.", 11));
        body.Children.Add(Label(Flag("WarmShiftEnabled") ? $"Night tint from {Txt("WarmShiftStartText")} to {Txt("WarmShiftEndText")}." : "Night tint is off.", 11));
        body.Children.Add(Label(Flag("InfoPanelShowSummary") ? "Info panel shows the summary straight away." : "Info panel keeps the summary behind a button.", 11));
        return Section("COMFORT", body);
    }

    private sealed class AdjustedSample : Control
    {
        public double Brightness { get; set; }

        public double Contrast { get; set; }

        public double Saturation { get; set; }

        public bool AutoLevels { get; set; }

        public override void Render(DrawingContext context)
        {
            context.Custom(new SampleOperation(new Rect(Bounds.Size), ImageAdjustmentMath.CreateColorMatrix(Brightness, Contrast, Saturation), AutoLevels));
        }
    }

    private sealed class SampleOperation(Rect bounds, float[] matrix, bool levels) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public void Dispose()
        {
        }

        public bool Equals(ICustomDrawOperation? other) => false;

        public bool HitTest(Point p) => false;

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            using var paint = new SKPaint { ColorFilter = SKColorFilter.CreateColorMatrix(matrix), IsAntialias = true };
            float w = (float)bounds.Width;
            float h = (float)bounds.Height;
            void Fill(float x, float y, float rw, float rh, string hex)
            {
                paint.Color = SKColor.Parse(hex);
                canvas.DrawRect(x * w, y * h, rw * w, rh * h, paint);
            }

            Fill(0, 0, 1, 1, levels ? "#D9CDB0" : "#E9DCC0");
            Fill(0.09f, 0.07f, 0.39f, 0.29f, "#C9A96A");
            Fill(0.52f, 0.07f, 0.4f, 0.17f, "#8A9BB0");
            Fill(0.52f, 0.26f, 0.4f, 0.32f, "#B55A42");
            Fill(0.09f, 0.39f, 0.39f, 0.19f, "#6C8A6A");
            Fill(0.09f, 0.61f, 0.83f, 0.32f, "#D4B483");
            paint.Color = SKColor.Parse("#2B2B2B");
            canvas.DrawCircle(0.29f * w, 0.22f * h, 0.08f * w, paint);
        }
    }
}
