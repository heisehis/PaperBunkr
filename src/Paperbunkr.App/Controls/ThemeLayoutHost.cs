using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Theming;
using Paperbunkr.App.Theming.Layout;
using Paperbunkr.App.Theming.Motion;

namespace Paperbunkr.App.Controls;

public sealed class ThemeLayoutHost : Decorator
{
    public static readonly StyledProperty<string> ScreenProperty = AvaloniaProperty.Register<ThemeLayoutHost, string>(nameof(Screen), string.Empty);

    private Control? _builtIn;
    private ThemeLayoutRenderResult? _rendered;
    private ThemeLayoutDocument? _document;
    private string? _activeBreakpoint;
    private bool _rebuildQueued;
    private bool _attached;
    private int _rebuildGeneration;

    public string Screen
    {
        get => GetValue(ScreenProperty);
        set => SetValue(ScreenProperty, value);
    }

    public ThemeLayoutContract? Contract { get; set; }

    public Func<ThemeLayoutNode, Control?>? CreateSlot { get; set; }

    public Func<string, object?>? GetBinding { get; set; }

    public Func<string, ICommand?>? GetCommand { get; set; }

    public Action<Control, string>? ApplyMotion { get; set; }

    public bool IsCustomLayoutActive => _rendered is not null;

    public string? ActiveBreakpoint => _activeBreakpoint;

    public IReadOnlyList<ThemeDiagnostic> Diagnostics { get; private set; } = Array.Empty<ThemeDiagnostic>();

    public Control? FindNode(string nodeId) => _rendered is not null && _rendered.Controls.TryGetValue(nodeId, out var control) ? control : null;

    public event Action? LayoutApplied;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _builtIn ??= Child;
        _attached = true;
        ThemeLayoutSource.Changed += QueueRebuild;
        ThemeExtensionRegistry.Changed += QueueRebuild;
        RebuildNow();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        ThemeLayoutSource.Changed -= QueueRebuild;
        ThemeExtensionRegistry.Changed -= QueueRebuild;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        if (_document is not null && _document.BreakpointFor(e.NewSize.Width)?.Name != _activeBreakpoint)
        {
            QueueRebuild();
        }
    }

    public void RefreshBindings() => _rendered?.Refresh();

    private void QueueRebuild()
    {
        if (_rebuildQueued || !_attached)
        {
            return;
        }

        _rebuildQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _rebuildQueued = false;
            if (_attached)
            {
                RebuildNow();
            }
        });
    }

    public void RebuildNow()
    {
        _builtIn ??= Child;
        var diagnostics = new List<ThemeDiagnostic>();
        ThemeLayoutRenderResult? rendered = null;
        ThemeLayoutDocument? document = null;
        string? breakpointName = null;

        var layout = Contract is null ? null : ThemeLayoutSource.LayoutFor(Screen);
        if (layout is not null && Contract is not null && CreateSlot is not null)
        {
            try
            {
                document = ThemeLayoutValidator.Validate(layout, Contract, diagnostics, ThemeLayoutSource.PatchesFor(Screen));
                if (document is not null)
                {
                    var breakpoint = document.BreakpointFor(Bounds.Width > 0 ? Bounds.Width : double.MaxValue);
                    breakpointName = breakpoint?.Name;
                    rendered = ThemeLayoutRenderer.Render(document.RootFor(breakpoint), new ThemeLayoutRenderContext
                    {
                        CreateSlot = CreateSlot,
                        GetBinding = name => GetBinding?.Invoke(name),
                        GetCommand = name => GetCommand?.Invoke(name),
                        OpenAsset = ThemeLayoutSource.OpenAsset,
                        GetMaterial = ThemeLayoutSource.Material,
                        CreateExtension = ThemeExtensionRegistry.Create,
                        ApplyMotion = (control, motion) => ApplyMotion?.Invoke(control, motion),
                    });

                    foreach (var extension in document.Root.SelfAndDescendants().Where(n => n.Type == "Extension"))
                    {
                        string provider = extension.Text("provider") ?? string.Empty;
                        if (!ThemeExtensionRegistry.ProviderIds.Contains(provider))
                        {
                            diagnostics.Add(new ThemeDiagnostic(
                                ThemeDiagnosticSeverity.Information, ThemeDiagnosticCodes.MissingProvider,
                                $"'{extension.Id}' uses the extension '{provider}', which is not installed; its fallback is shown.", $"layouts.{Screen}.{extension.Id}", FallbackUsed: true));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                rendered = null;
                document = null;
                diagnostics.Add(new ThemeDiagnostic(
                    ThemeDiagnosticSeverity.Error, ThemeDiagnosticCodes.InvalidLayout,
                    $"The theme's {Screen} layout could not be built ({ex.Message}). The built-in layout is used.", $"layouts.{Screen}", FallbackUsed: true));
            }
        }

        Diagnostics = diagnostics;
        ThemeLayoutSource.Report(Screen, diagnostics);

        var replacement = rendered?.Root ?? _builtIn;
        bool changed = !ReferenceEquals(replacement, Child);
        _rendered = rendered;
        _document = document;
        _activeBreakpoint = breakpointName;

        if (changed)
        {
            TimeSpan exitDuration = Child is Control previous ? PlayExitTree(previous) : TimeSpan.Zero;
            int generation = ++_rebuildGeneration;
            if (exitDuration > TimeSpan.Zero && _attached)
            {
                DispatcherTimer.RunOnce(() =>
                {
                    if (_attached && generation == _rebuildGeneration)
                    {
                        Child = replacement;
                        LayoutApplied?.Invoke();
                    }
                }, exitDuration);
            }
            else
            {
                Child = replacement;
                LayoutApplied?.Invoke();
            }
        }
    }

    private static TimeSpan PlayExitTree(Control root)
    {
        TimeSpan longest = ThemeMotionRuntime.PlayExit(root);
        foreach (var control in root.GetVisualDescendants().OfType<Control>())
        {
            var duration = ThemeMotionRuntime.PlayExit(control);
            if (duration > longest)
            {
                longest = duration;
            }
        }

        return longest;
    }
}
