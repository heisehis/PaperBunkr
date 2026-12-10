using System.Threading.Tasks;

namespace Paperbunkr.App.Services;

internal static class DeleteConfirmation
{
    public const string ConfirmLabel = "Move to Recycle Bin";

    public static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    public static string Message(string subject, int fileCount) =>
        $"Remove {subject} from the library and move {(fileCount == 1 ? "its file" : "their files")} to the Recycle Bin?";

    public static Task<bool> AskAsync(IDialogService dialogs, string title, string subject, int fileCount) =>
        dialogs.ConfirmAsync(Message(subject, fileCount), title: title, confirmLabel: ConfirmLabel, cancelLabel: "Cancel", isDestructive: true);
}
