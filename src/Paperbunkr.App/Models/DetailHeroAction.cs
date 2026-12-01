using System.Windows.Input;
using FluentIcons.Common;

namespace Paperbunkr.App.Models;

public sealed record DetailHeroAction(string Label, ICommand? Command, bool IsPrimary = false, bool IsEnabled = true, Symbol? Icon = null, object? FlyoutContext = null)
{
    public bool HasIcon => Icon is not null;

    public Symbol IconGlyph => Icon ?? Symbol.Circle;

    public bool HasFlyout => FlyoutContext is not null;
}
