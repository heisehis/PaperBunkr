using System.Collections.Generic;
using System.Threading.Tasks;

namespace Paperbunkr.App.Services;

public interface IDialogService
{
    Task<int> ShowAsync(ConfirmDialogRequest request);

    Task<bool> ConfirmAsync(string message, string? title = null, string confirmLabel = "Confirm",
        string cancelLabel = "Cancel", bool isDestructive = false);
}

public sealed record ConfirmDialogRequest(
    string Message,
    string? Title = null,
    IReadOnlyList<string>? Items = null,
    string PrimaryLabel = "Confirm",
    string? SecondaryLabel = "Cancel",
    bool IsDestructive = false);
