using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Paperbunkr.App.Controls;

public sealed class EmptyState : TemplatedControl
{
    public static readonly StyledProperty<EmptyIllustrationKind> KindProperty =
        AvaloniaProperty.Register<EmptyState, EmptyIllustrationKind>(nameof(Kind));

    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Title));

    public static readonly StyledProperty<string?> ReasonProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Reason));

    public static readonly StyledProperty<string?> ActionTextProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(ActionText));

    public static readonly StyledProperty<ICommand?> ActionCommandProperty =
        AvaloniaProperty.Register<EmptyState, ICommand?>(nameof(ActionCommand));

    public static readonly StyledProperty<bool> IsErrorProperty =
        AvaloniaProperty.Register<EmptyState, bool>(nameof(IsError));

    static EmptyState()
    {
        IsErrorProperty.Changed.AddClassHandler<EmptyState>((state, _) => state.PseudoClasses.Set(":error", state.IsError));
    }

    public EmptyIllustrationKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public string? Reason { get => GetValue(ReasonProperty); set => SetValue(ReasonProperty, value); }

    public string? ActionText { get => GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

    public ICommand? ActionCommand { get => GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

    public bool IsError { get => GetValue(IsErrorProperty); set => SetValue(IsErrorProperty, value); }
}
