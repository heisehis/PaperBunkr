using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Platform;
using Paperbunkr.App.Services.Splash;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.App.Theming.Motion;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class SplashWindow : Window
{
    private readonly bool _reducedMotion;
    private readonly bool _ambientMotionEnabled;
    private readonly ScaleTransform _logoScale = new(1, 1);
    private readonly CancellationTokenSource _motionCts = new();
    private bool _closing;

    public SplashWindow()
        : this(TryGetReducedMotion(), TryGetAmbientMotionEnabled())
    {
    }

    private static bool TryGetAmbientMotionEnabled()
    {
        if (SafeModeState.Active)
        {
            return false;
        }

        try
        {
            var service = new ThemeService();
            MotionPolicy.SetPreference(service.GetMotionPreference());
            MotionPolicy.SetEffectQuality(service.GetEffectQuality());
            MotionPolicy.RefreshSystemPreference();
            return service.GetSplashAmbientMotion() && MotionPolicy.AllowsContinuous();
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Splash: ambient-motion lookup failed ({ex.GetType().Name}) - assuming on.");
            return true;
        }
    }

    private static bool TryGetReducedMotion()
    {
        try
        {
            return new ThemeService().GetReducedMotion();
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Splash: reduced-motion lookup failed ({ex.GetType().Name}) - assuming motion on.");
            return false;
        }
    }

    public SplashWindow(bool reducedMotion)
        : this(reducedMotion, ambientMotionEnabled: true)
    {
    }

    public SplashWindow(bool reducedMotion, bool ambientMotionEnabled)
        : this(reducedMotion, ambientMotionEnabled, ChoosePalette())
    {
    }

    public SplashWindow(bool reducedMotion, bool ambientMotionEnabled, SplashPalette palette)
    {
        _reducedMotion = reducedMotion || !MotionPolicy.AllowsMotion(MotionRole.Reveal);
        _ambientMotionEnabled = ambientMotionEnabled;
        Palette = palette;
        ApplyPalette(palette);
        InitializeComponent();

        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        LogoImage.RenderTransform = _logoScale;
        Card.CornerRadius = new CornerRadius(palette.CornerRadius);
        LoadingBar.Transitions = new Transitions
        {
            new DoubleTransition
            {
                Property = Avalonia.Controls.Primitives.RangeBase.ValueProperty,
                Duration = Paperbunkr.App.Controls.MotionTokens.Get(MotionRole.Replace).Fade,
                Easing = this.TryFindResource("PbMotionEase", out var ease) && ease is Easing e ? e : new CubicEaseOut(),
            },
        };

        var accent = palette.Accent;
        AmbientDots.DotColor = accent;
        Effects.EffectName = palette.Effect;
        Effects.Surface = palette.Surface;
        Effects.Accent = accent;
        Effects.Ink = palette.Text;
        if (GlowBorder.Background is RadialGradientBrush glowBrush && glowBrush.GradientStops.Count == 2)
        {
            byte alpha = palette.IsLight ? (byte)0x59 : (byte)0x8C;
            glowBrush.GradientStops[0].Color = Color.FromArgb(alpha, accent.R, accent.G, accent.B);
            glowBrush.GradientStops[1].Color = Color.FromArgb(0x00, accent.R, accent.G, accent.B);
        }
        if (LoadingBar.Foreground is LinearGradientBrush progressBrush && progressBrush.GradientStops.Count == 2)
        {
            progressBrush.GradientStops[0].Color = accent;
            progressBrush.GradientStops[1].Color = palette.AccentText;
        }

        if (_reducedMotion)
        {
            LogoImage.Opacity = 1;
            GlowBorder.Opacity = 0.5;
            Effects.ShowStatic();
        }

        if (Effects.IsActiveEffect)
        {
            HeroPanel.Opacity = 0;
            FooterRow.Opacity = 0;
            LoadingBar.Opacity = 0;
            DataContextChanged += OnSceneDataContextChanged;
        }

        Opened += OnOpened;
    }

    public SplashPalette Palette { get; }

    private static SplashPalette ChoosePalette()
    {
        try
        {
            var snapshot = new SplashThemeStore(SplashThemeStore.DefaultPath()).Load();
            PlatformThemeVariant? os = Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant;
            return SplashThemeChooser.Choose(snapshot, os, DateTime.Now.Hour);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Splash: theme snapshot lookup failed ({ex.GetType().Name}) - using the default theme.");
            return SplashPalette.Default;
        }
    }

    private void ApplyPalette(SplashPalette p)
    {
        void Set(string name, Color color)
        {
            Resources[$"Pb{name}Color"] = color;
            Resources[$"Pb{name}Brush"] = new SolidColorBrush(color);
        }

        Set("Surface1", p.Surface);
        Set("Bg", p.Surface);
        Set("Text", p.Text);
        Set("TextMuted", p.TextMuted);
        Set("TextFaint", p.TextFaint);
        Set("Border", p.Border);
        Set("Accent", p.Accent);
        Set("AccentText", p.AccentText);
        Set("AccentSoft", p.AccentSoft);
        RequestedThemeVariant = p.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        if (_reducedMotion || _closing)
        {
            LogoImage.Opacity = 1;
            return;
        }

        if (Effects.IsActiveEffect)
        {
            if (_ambientMotionEnabled)
            {
                Effects.Start();
            }
            else
            {
                Effects.ShowStatic();
            }

            return;
        }

        DiagnosticsService.LogMilestone("Splash: Opened - starting emblem motion.");
        _ = RunMotionAsync(_motionCts.Token);

        if (_ambientMotionEnabled)
        {
            AmbientDots.Start();
        }
    }

    private void OnSceneDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not SplashViewModel viewModel)
        {
            return;
        }

        void Push()
        {
            Effects.Progress = viewModel.Progress;
            Effects.Status = viewModel.StatusMessage;
            Effects.Version = viewModel.VersionText;
        }

        viewModel.PropertyChanged += (_, _) => Push();
        Push();
    }

    private async Task RunMotionAsync(CancellationToken ct)
    {
        try
        {
            var entrance = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(480),
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0d),
                            new Setter(ScaleTransform.ScaleXProperty, 0.88d),
                            new Setter(ScaleTransform.ScaleYProperty, 0.88d),
                        },
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1d),
                            new Setter(ScaleTransform.ScaleXProperty, 1d),
                            new Setter(ScaleTransform.ScaleYProperty, 1d),
                        },
                    },
                },
            };

            await entrance.RunAsync(LogoImage, ct);

            if (ct.IsCancellationRequested)
            {
                return;
            }

            LogoImage.Opacity = 1;

            var breatheScale = new Animation
            {
                Duration = TimeSpan.FromSeconds(1.6),
                IterationCount = IterationCount.Infinite,
                PlaybackDirection = PlaybackDirection.Alternate,
                Easing = new SineEaseInOut(),
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0d),
                        Setters =
                        {
                            new Setter(ScaleTransform.ScaleXProperty, 1d),
                            new Setter(ScaleTransform.ScaleYProperty, 1d),
                        },
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1d),
                        Setters =
                        {
                            new Setter(ScaleTransform.ScaleXProperty, 1.06d),
                            new Setter(ScaleTransform.ScaleYProperty, 1.06d),
                        },
                    },
                },
            };
            var breatheGlow = new Animation
            {
                Duration = TimeSpan.FromSeconds(1.6),
                IterationCount = IterationCount.Infinite,
                PlaybackDirection = PlaybackDirection.Alternate,
                Easing = new SineEaseInOut(),
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0.32d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0.8d) } },
                },
            };

            await Task.WhenAll(
                breatheScale.RunAsync(LogoImage, ct),
                breatheGlow.RunAsync(GlowBorder, ct));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Splash: emblem motion failed ({ex.GetType().Name}: {ex.Message}) - showing static emblem.");
            try { LogoImage.Opacity = 1; } catch {  }
        }
    }

    public async Task FadeOutAndCloseAsync()
    {
        _closing = true;
        _motionCts.Cancel();
        AmbientDots.Stop();
        Effects.Stop();

        var fade = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(150),
            Easing = new CubicEaseIn(),
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } },
            },
        };

        await fade.RunAsync(this);
        Close();
    }
}
