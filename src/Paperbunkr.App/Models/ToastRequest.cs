using System.Collections.Generic;
using System.Windows.Input;

namespace Paperbunkr.App.Models;

public sealed record ToastRequest(
    string Title,
    string? Message = null,
    ToastSeverity Severity = ToastSeverity.Info,
    IReadOnlyList<ToastAction>? Actions = null)
{
    public bool Expires { get; init; }
}

public sealed record ToastAction(string Label, ICommand Command);

public enum ToastSeverity
{
    Info,
    Success,
    Warning,
    Error,
}
