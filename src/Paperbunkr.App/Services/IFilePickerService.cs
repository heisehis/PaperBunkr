using System;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public interface IFilePickerService
{
    Task<string?> PickOpenFileAsync(string title, string extension, string extensionLabel);

    async Task<IReadOnlyList<string>> PickOpenFilesAsync(string title, string extension, string extensionLabel)
    {
        string? path = await PickOpenFileAsync(title, extension, extensionLabel);
        return path is null ? Array.Empty<string>() : new[] { path };
    }

    Task<string?> PickPluginPackageFileAsync(string title) =>
        PickOpenFileAsync(title, "zip", "Plugin Package (.zip)");

    Task<string?> PickSaveFileAsync(string title, string suggestedFileName, string extension, string extensionLabel);

    Task<string?> PickFolderAsync(string title);

    Task SetClipboardTextAsync(string text);
}
