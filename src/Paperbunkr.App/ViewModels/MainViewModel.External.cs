using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Reader;
using Paperbunkr.App.Services.Reader.Store;

namespace Paperbunkr.App.ViewModels;

public partial class MainViewModel
{
    private FileReaderStore? _externalStore;
    private string? _externalPath;

    public bool OpenFromArguments(string[] args)
    {
        if (NavigationCliArgs.TryParseFilePathArg(args, out var filePath) && filePath is not null)
        {
            OpenFilePath(filePath);
            return true;
        }

        if (NavigationCliArgs.TryParseBookFilePathArg(args, out var bookPath, out var format) && bookPath is not null)
        {
            OpenBookFilePath(bookPath, format);
            return true;
        }

        if (NavigationCliArgs.TryParseOpenArg(args, out var target) && target is not null)
        {
            OpenDeepLink(target);
            return true;
        }

        return false;
    }

    internal void OpenExternalFile(string path)
    {
        var recent = new RecentReaderFiles();
        _externalStore = new FileReaderStore(path, LibraryReaderStore.Instance.ReadSettings(), recent);
        _externalPath = Path.GetFullPath(path);
        Reader.LibraryActionCommand ??= new AsyncRelayCommand(AddOpenFileToLibraryAsync);
        GoReaderForIssue(_externalStore.OpenedId);
    }

    public void OpenIssueAtPage(int issueId, int pageNumber) => GoReaderForIssueAtPage(issueId, pageNumber);

    private void SelectReaderStore(int issueId)
    {
        if (issueId < 0 && _externalStore is { } external)
        {
            Reader.Store = external;
            Reader.LibraryActionLabel = "Add to library";
            return;
        }

        Reader.Store = LibraryReaderStore.Instance;
        Reader.LibraryActionLabel = null;
    }

    private async Task AddOpenFileToLibraryAsync()
    {
        if (_externalStore is null || Reader.LoadedIssue?.FilePath is not { } path)
        {
            return;
        }

        int page = Reader.CurrentPageNumber;
        Reader.SuspendReading();
        try
        {
            int issueId = await ExternalFileImport.AddAsync(path, new RecentReaderFiles());
            GoReaderForIssueAtPage(issueId, page);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Add to library failed: {ex.GetType().Name} {ex.Message}");
            ShowToast("Couldn't add to library", ex.Message);
        }
    }
}
