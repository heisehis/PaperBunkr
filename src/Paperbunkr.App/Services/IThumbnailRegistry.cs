using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public interface IThumbnailRegistry
{
    string? GetClassesValue(string keyPath, string? valueName = null);

    void SetClassesValue(string keyPath, string? valueName, string value);

    bool ClassesKeyExists(string keyPath);

    void DeleteClassesKeyTree(string keyPath);

    IReadOnlyDictionary<string, string> GetSaved(string extension);

    void SetSaved(string extension, string location, string previousValue);

    void DeleteSaved(string extension);

    void DeleteSavedLocation(string extension, string location);

    IReadOnlyList<string> SavedExtensions();

    string? GetEffectiveHandlerClsid(string extension);

    string? DescribeHandler(string clsid);

    void RefreshShell();
}
