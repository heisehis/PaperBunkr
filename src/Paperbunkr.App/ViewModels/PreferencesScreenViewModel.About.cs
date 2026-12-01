using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;

namespace Paperbunkr.App.ViewModels;

public partial class PreferencesScreenViewModel
{
    public static class AboutTabKeys
    {
        public const string Overview = "overview";
        public const string Changelog = "changelog";
        public const string Legal = "legal";
    }

    private static readonly Regex LastUpdatedLine = new(@"^\s*\*\*Last updated:\*\*\s*(?<date>.+?)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    public SettingsTabs AboutTabs { get; } = new(new SettingsTabItem[]
    {
        new(AboutTabKeys.Overview, "Overview"),
        new(AboutTabKeys.Changelog, "Changelog"),
        new(AboutTabKeys.Legal, "Legal & notices"),
    });

    public IReadOnlyList<LegalDocument> LegalDocumentList => LegalDocuments.All;

    public string AboutVersionLine => BuildLabel is { Length: > 0 } build
        ? $"Version {CurrentVersion} · build {build} · Comic and manga library"
        : $"Version {CurrentVersion} · Comic and manga library";

    internal TimeSpan CopiedFeedbackDuration { get; set; } = TimeSpan.FromSeconds(2);

    internal Func<string, Task> ClipboardTextWriter { get; set; } = ClipboardHelper.CopyTextAsync;

    internal Func<string, bool> ShellOpener { get; set; } = ExternalLinks.TryShellOpen;

    public ObservableCollection<ChangelogRow> ChangelogRows { get; } = new();

    [ObservableProperty]
    private bool _hasChangelog;

    private void RefreshChangelog()
    {
        ChangelogRows.Clear();
        foreach (var row in ChangelogSelection.BuildRows(ChangelogParser.LoadBundledEntries(), ReleaseVersion.Current))
        {
            ChangelogRows.Add(row);
        }

        HasChangelog = ChangelogRows.Count > 0;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedLegalDocumentTitle))]
    private LegalDocument? _selectedLegalDocument;

    public string? SelectedLegalDocumentTitle => SelectedLegalDocument?.Title;

    [ObservableProperty]
    private IReadOnlyList<MdBlock> _selectedLegalDocumentBlocks = Array.Empty<MdBlock>();

    [ObservableProperty]
    private string? _selectedLegalDocumentUpdated;

    [ObservableProperty]
    private bool _isLegalDocumentViewerOpen;

    [ObservableProperty]
    private bool _legalDocumentCopied;

    [ObservableProperty]
    private bool _versionInfoCopied;

    private string _selectedLegalDocumentText = string.Empty;

    [RelayCommand]
    private void OpenLegalDocument(string? fileName)
    {
        var document = LegalDocuments.Find(fileName);
        if (document is null)
        {
            return;
        }

        string path = Path.Combine(AppContext.BaseDirectory, document.FileName);
        if (!File.Exists(path))
        {
            return;
        }

        string text = File.ReadAllText(path);
        string? updated = null;
        string body = text;
        if (!document.Preformatted)
        {
            var match = LastUpdatedLine.Match(text);
            if (match.Success)
            {
                updated = match.Groups["date"].Value;
                body = text.Remove(match.Index, match.Length);
            }
        }

        _selectedLegalDocumentText = text;
        SelectedLegalDocument = document;
        SelectedLegalDocumentUpdated = updated;
        SelectedLegalDocumentBlocks = document.Preformatted ? MarkdownLite.Preformatted(text) : MarkdownLite.Parse(body);
        LegalDocumentCopied = false;
        IsLegalDocumentViewerOpen = true;
    }

    [RelayCommand]
    private void CloseLegalDocumentViewer() => IsLegalDocumentViewerOpen = false;

    [RelayCommand]
    private void OpenLegalLink(string? target)
    {
        switch (LinkTargetResolver.Resolve(target))
        {
            case LinkTargetKind.Document:
                OpenLegalDocument(target);
                break;
            case LinkTargetKind.Web:
                ShellOpener(target!.Trim());
                break;
        }
    }

    [RelayCommand]
    private async Task CopyLegalDocument()
    {
        if (_selectedLegalDocumentText.Length == 0 || !await TryCopy(_selectedLegalDocumentText))
        {
            return;
        }

        LegalDocumentCopied = true;
        await Task.Delay(CopiedFeedbackDuration);
        LegalDocumentCopied = false;
    }

    [RelayCommand]
    private async Task CopyVersionInfo()
    {
        if (!await TryCopy(AboutInfo.VersionReport()))
        {
            return;
        }

        VersionInfoCopied = true;
        await Task.Delay(CopiedFeedbackDuration);
        VersionInfoCopied = false;
    }

    [RelayCommand]
    private void OpenProjectLink(string? url)
    {
        if (LinkTargetResolver.Resolve(url) == LinkTargetKind.Web)
        {
            ShellOpener(url!);
        }
    }

    [RelayCommand]
    private void OpenLogsFolder() => OpenAppFolder(AppDataPaths.Combine("logs"));

    [RelayCommand]
    private void OpenDataFolder() => OpenAppFolder(AppDataPaths.Root);

    private void OpenAppFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception)
        {
            return;
        }

        ShellOpener(path);
    }

    private async Task<bool> TryCopy(string text)
    {
        try
        {
            await ClipboardTextWriter(text);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
