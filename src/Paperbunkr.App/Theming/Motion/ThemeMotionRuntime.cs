using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Theming.Motion;

public static class ThemeMotionRuntime
{
    private const int MaxChain = 8;

    private static Dictionary<string, ThemeMotionDefinition> s_definitions = new(StringComparer.Ordinal);
    private static readonly ConditionalWeakTable<Control, ThemeMotionDefinition> s_exitMotions = new();
    private static ThemeEffectQuality s_quality = ThemeEffectQuality.High;
    private static Paperbunkr.Data.Entities.MotionPreferenceMode s_preference = Paperbunkr.Data.Entities.MotionPreferenceMode.System;

    public static IReadOnlyList<ThemeDiagnostic> Diagnostics { get; private set; } = Array.Empty<ThemeDiagnostic>();

    public static List<string> Started { get; } = new();

    internal static Func<bool> IsBatteryLow { get; set; } = BatteryStatusInterop.IsThrottled;

    public static void Configure(IReadOnlyDictionary<string, JsonObject> motions, ThemeEffectQuality quality, bool reducedMotion) =>
        Configure(motions, quality, reducedMotion
            ? Paperbunkr.Data.Entities.MotionPreferenceMode.Reduced
            : Paperbunkr.Data.Entities.MotionPreferenceMode.Full);

    public static void Configure(IReadOnlyDictionary<string, JsonObject> motions, ThemeEffectQuality quality,
        Paperbunkr.Data.Entities.MotionPreferenceMode preference)
    {
        var diagnostics = new List<ThemeDiagnostic>();
        var definitions = new Dictionary<string, ThemeMotionDefinition>(StringComparer.Ordinal);
        foreach (var (name, source) in motions)
        {
            if (ThemeMotionDefinition.Parse(name, source, diagnostics) is { } definition)
            {
                definitions[name] = definition;
            }
        }

        foreach (var definition in definitions.Values.Where(d => d.Then is not null && !definitions.ContainsKey(d.Then!) && !ThemeMotionDefinition.Presets.ContainsKey(d.Then!)))
        {
            diagnostics.Add(new ThemeDiagnostic(ThemeDiagnosticSeverity.Warning, ThemeDiagnosticCodes.InvalidMotion, $"Motion '{definition.Name}' continues with '{definition.Then}', which is not defined; it just ends.", $"motion.{definition.Name}.then"));
        }

        s_definitions = definitions;
        s_quality = quality;
        MotionPolicy.SetEffectQuality(quality);
        s_preference = preference;
        MotionPolicy.SetPreference(preference);
        Diagnostics = diagnostics;
    }

    public static void SetReducedMotion(bool reducedMotion)
    {
        s_preference = reducedMotion
            ? Paperbunkr.Data.Entities.MotionPreferenceMode.Reduced
            : Paperbunkr.Data.Entities.MotionPreferenceMode.Full;
        MotionPolicy.SetPreference(s_preference);
    }

    public static void SetPreference(Paperbunkr.Data.Entities.MotionPreferenceMode preference)
    {
        s_preference = preference;
        MotionPolicy.SetPreference(preference);
    }

    public static ThemeMotionDefinition? Find(string name) =>
        s_definitions.TryGetValue(name, out var definition) ? definition : ThemeMotionDefinition.Presets.GetValueOrDefault(name);

    public static bool WouldPlay(ThemeMotionDefinition definition)
    {
        var mode = MotionPolicy.Effective(s_preference);
        if (definition.IsContinuous)
        {
            return MotionPolicy.AllowsContinuous(mode, s_quality, IsBatteryLow());
        }

        var role = definition.Trigger is ThemeMotionTrigger.Hover or ThemeMotionTrigger.Focus or ThemeMotionTrigger.Pressed or ThemeMotionTrigger.Selected
            ? MotionRole.Hover
            : MotionRole.Reveal;
        return MotionPolicy.Resolve(role, mode, s_quality).AllowsTransform;
    }

    public static void Play(Control control, string name)
    {
        if (Find(name) is not { } definition)
        {
            return;
        }

        switch (definition.Trigger)
        {
            case ThemeMotionTrigger.Hover:
                control.PointerEntered += (_, _) => Start(control, definition, 0);
                break;
            case ThemeMotionTrigger.Focus:
                control.GotFocus += (_, _) => Start(control, definition, 0);
                break;
            case ThemeMotionTrigger.Pressed:
                control.PointerPressed += (_, _) => Start(control, definition, 0);
                break;
            case ThemeMotionTrigger.Selected:
                control.PropertyChanged += (_, e) =>
                {
                    if ((e.Property.Name is "IsSelected" or "IsChecked") && Equals(e.NewValue, true))
                    {
                        Start(control, definition, 0);
                    }
                };
                break;
            case ThemeMotionTrigger.Exit:
                s_exitMotions.Remove(control);
                s_exitMotions.Add(control, definition);
                break;
            case ThemeMotionTrigger.Enter:
                PlayWhenAttached(control, definition);
                control.PropertyChanged += (_, e) =>
                {
                    if (e.Property.Name == "IsVisible" && Equals(e.NewValue, true))
                    {
                        Start(control, definition, 0);
                    }
                };
                break;
            default:
                PlayWhenAttached(control, definition);
                break;
        }
    }

    public static TimeSpan PlayExit(Control control)
    {
        if (!s_exitMotions.TryGetValue(control, out var definition) || !WouldPlay(definition) || !control.IsAttachedToVisualTree())
        {
            return TimeSpan.Zero;
        }

        Start(control, definition, 0);
        return definition.Delay + TimeSpan.FromTicks(definition.Duration.Ticks * definition.Iterations);
    }

    private static void PlayWhenAttached(Control control, ThemeMotionDefinition definition)
    {
        if (control.IsAttachedToVisualTree())
        {
            Start(control, definition, 0);
            return;
        }

        void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            control.AttachedToVisualTree -= OnAttached;
            Dispatcher.UIThread.Post(() => Start(control, definition, 0), DispatcherPriority.Loaded);
        }

        control.AttachedToVisualTree += OnAttached;
    }

    private static void Start(Control control, ThemeMotionDefinition definition, int chain)
    {
        if (!WouldPlay(definition) || !control.IsAttachedToVisualTree())
        {
            return;
        }

        try
        {
            if (ElementComposition.GetElementVisual(control) is not { } visual)
            {
                return;
            }

            var compositor = visual.Compositor;
            var easing = EasingFor(definition.Easing);

            void Configure(KeyFrameAnimation animation)
            {
                animation.Duration = definition.Duration;
                animation.DelayTime = definition.Delay;
                if (definition.IsContinuous)
                {
                    animation.IterationBehavior = AnimationIterationBehavior.Forever;
                }
                else
                {
                    animation.IterationBehavior = AnimationIterationBehavior.Count;
                    animation.IterationCount = definition.Iterations;
                }
            }

            if (definition.AnimatesOpacity)
            {
                var animation = compositor.CreateScalarKeyFrameAnimation();
                foreach (var frame in definition.Keyframes)
                {
                    animation.InsertKeyFrame((float)frame.At, (float)(frame.Opacity ?? 1), easing);
                }

                Configure(animation);
                visual.StartAnimation("Opacity", animation);
            }

            if (definition.AnimatesScale || definition.AnimatesRotation)
            {
                visual.CenterPoint = new Vector3D(control.Bounds.Width / 2, control.Bounds.Height / 2, 0);
            }

            if (definition.AnimatesScale)
            {
                var animation = compositor.CreateVector3DKeyFrameAnimation();
                foreach (var frame in definition.Keyframes)
                {
                    double scale = frame.Scale ?? 1;
                    animation.InsertKeyFrame((float)frame.At, new Vector3D(scale, scale, 1), easing);
                }

                Configure(animation);
                visual.StartAnimation("Scale", animation);
            }

            if (definition.AnimatesRotation)
            {
                var animation = compositor.CreateScalarKeyFrameAnimation();
                foreach (var frame in definition.Keyframes)
                {
                    animation.InsertKeyFrame((float)frame.At, (float)((frame.Rotate ?? 0) * Math.PI / 180), easing);
                }

                Configure(animation);
                visual.StartAnimation("RotationAngle", animation);
            }

            if (definition.AnimatesTranslation)
            {
                var origin = visual.Offset;
                var animation = compositor.CreateVector3DKeyFrameAnimation();
                foreach (var frame in definition.Keyframes)
                {
                    animation.InsertKeyFrame((float)frame.At, new Vector3D(origin.X + (frame.TranslateX ?? 0), origin.Y + (frame.TranslateY ?? 0), origin.Z), easing);
                }

                Configure(animation);
                visual.StartAnimation("Offset", animation);
            }

            Record(definition.Name);

            if (definition.Then is { } next && !definition.IsContinuous && chain < MaxChain && Find(next) is { } following)
            {
                var wait = definition.Delay + TimeSpan.FromTicks(definition.Duration.Ticks * definition.Iterations);
                DispatcherTimer.RunOnce(() => Start(control, following, chain + 1), wait);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
        {
        }
    }

    private static void Record(string name)
    {
        if (Started.Count >= 256)
        {
            Started.RemoveRange(0, 128);
        }

        Started.Add(name);
    }

    private static Easing EasingFor(string name) => name.ToLowerInvariant() switch
    {
        "linear" => new LinearEasing(),
        "cubicin" => new CubicEaseIn(),
        "cubicinout" => new CubicEaseInOut(),
        "quadout" => new QuadraticEaseOut(),
        "quadinout" => new QuadraticEaseInOut(),
        "sineinout" => new SineEaseInOut(),
        "backout" or "spring" => new DampedSpringEasing(),
        "expoout" => new ExponentialEaseOut(),
        _ => new CubicEaseOut(),
    };
}
