using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using FluentAvalonia.Styling;

namespace Paperbunkr.App.Theming.Runtime;

public sealed class ThemeApplyException : Exception
{
    public ThemeApplyException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

public sealed class ThemeApplyPlan
{
    public Dictionary<string, object?> Resources { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Removals { get; } = new(StringComparer.Ordinal);

    public ThemeVariant Variant { get; set; } = ThemeVariant.Dark;

    public Color? Accent { get; set; }

    public Color GlowColor { get; set; }

    public List<ThemeStateSkin> StateSkins { get; } = new();

    public void SetColor(string key, Color color)
    {
        Resources[$"Pb{key}Color"] = color;
        Resources[$"Pb{key}Brush"] = new SolidColorBrush(color);
    }
}

public static class ThemeRuntimeApplier
{
    public static ThemeApplyPlan BuildPlan(ResolvedTheme theme, Func<Color, ThemeApplyPlan, bool>? addGlow = null)
    {
        var plan = new ThemeApplyPlan
        {
            Variant = theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark,
            Accent = theme.Color("action.primary"),
        };

        foreach (var role in ThemeVocabulary.Roles)
        {
            if (role.Form == ThemeResourceForm.None || role.ResourceKey is null)
            {
                continue;
            }

            var token = theme.Token(role.Path);
            switch (role.Form)
            {
                case ThemeResourceForm.ColorAndBrush when token is { Value.Kind: ThemeValueKind.Color }:
                    plan.SetColor(role.ResourceKey, token.Value.Color);
                    break;
                case ThemeResourceForm.ColorOnly when token is { Value.Kind: ThemeValueKind.Color }:
                    plan.Resources[$"Pb{role.ResourceKey}Color"] = token.Value.Color;
                    break;
                case ThemeResourceForm.Number when token is { Value.Kind: ThemeValueKind.Number }:
                    plan.Resources[$"Pb{role.ResourceKey}"] = token.Value.Number;
                    break;
                case ThemeResourceForm.CornerRadius when token is { Value.Kind: ThemeValueKind.Number }:
                    plan.Resources[$"Pb{role.ResourceKey}"] = new CornerRadius(token.Value.Number);
                    break;
                case ThemeResourceForm.Number:
                    plan.Removals.Add($"Pb{role.ResourceKey}");
                    break;
            }
        }

        plan.Resources["PbThemeIsLight"] = theme.IsLight;

        if (theme.Color("glow.color") is { } glow)
        {
            plan.GlowColor = glow;
            addGlow?.Invoke(glow, plan);
        }

        return plan;
    }

    public static void Commit(ThemeApplyPlan plan) => Commit(plan, null);

    internal static void Commit(ThemeApplyPlan plan, Action<string>? beforeWrite)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        var resources = app.Resources;
        var undo = new List<(string Key, bool Existed, object? Value)>();
        var previousVariant = app.RequestedThemeVariant;
        Color? previousAccent = FindFluentTheme(app)?.CustomAccentColor;

        try
        {
            foreach (var (key, value) in plan.Resources)
            {
                bool existed = resources.TryGetValue(key, out object? current);
                if (existed && SameValue(current, value))
                {
                    continue;
                }

                beforeWrite?.Invoke(key);
                undo.Add((key, existed, current));
                resources[key] = value;
            }

            foreach (string key in plan.Removals)
            {
                if (resources.TryGetValue(key, out object? current))
                {
                    undo.Add((key, true, current));
                    resources.Remove(key);
                }
            }

            if (Dispatcher.UIThread.CheckAccess() && app.RequestedThemeVariant != plan.Variant)
            {
                app.RequestedThemeVariant = plan.Variant;
            }

            if (plan.Accent is { } accent && FindFluentTheme(app) is { } fluent && fluent.CustomAccentColor != accent)
            {
                fluent.CustomAccentColor = accent;
            }
        }
        catch (Exception ex)
        {
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                var (key, existed, value) = undo[i];
                try
                {
                    if (existed)
                    {
                        resources[key] = value;
                    }
                    else
                    {
                        resources.Remove(key);
                    }
                }
                catch
                {
                }
            }

            try
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    app.RequestedThemeVariant = previousVariant;
                }

                if (FindFluentTheme(app) is { } fluent)
                {
                    fluent.CustomAccentColor = previousAccent;
                }
            }
            catch
            {
            }

            throw new ThemeApplyException("The theme could not be applied; the previous one was restored.", ex);
        }
    }

    private static FluentAvaloniaTheme? FindFluentTheme(Application app)
    {
        foreach (var style in app.Styles)
        {
            if (style is FluentAvaloniaTheme theme)
            {
                return theme;
            }
        }

        return null;
    }

    private static bool SameValue(object? current, object? next)
    {
        if (ReferenceEquals(current, next))
        {
            return true;
        }

        if (current is null || next is null)
        {
            return false;
        }

        if (current is ISolidColorBrush a && next is ISolidColorBrush b)
        {
            return a.Color == b.Color && Math.Abs(a.Opacity - b.Opacity) < 0.0001;
        }

        if (current is IBrush || next is IBrush)
        {
            return false;
        }

        return current.Equals(next);
    }
}
