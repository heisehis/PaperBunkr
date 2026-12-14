using System.Linq;
using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetSparkleUpdater;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public partial class UpdateAvailableOverlayViewModel : ViewModelBase
{
    private readonly Func<AppCastItem, Task> _onDownload;
    private readonly Action _requestClose;

    public UpdateAvailableOverlayViewModel(Func<AppCastItem, Task> onDownload, Action requestClose)
    {
        _onDownload = onDownload;
        _requestClose = requestClose;
    }

    [ObservableProperty]
    private AppCastItem? _info;

    public string VersionText => Info is null ? string.Empty : $"v{Info.Version}";

    public string? ReleaseNotesUrl => Info?.Version is { Length: > 0 } version ? ProjectLinks.ReleaseNotes(version) : null;

    public string NotesText => PlainNotes(Info?.Description);

    public bool HasNotes => NotesText.Length > 0;

    public static string PlainNotes(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        string text = System.Text.RegularExpressions.Regex.Replace(html, "<(br|/p|/li|/h[1-6])\\s*/?>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty);
        text = System.Net.WebUtility.HtmlDecode(text);
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(12);
        string joined = string.Join("\n", lines);
        return joined.Length > 900 ? joined[..900] + "..." : joined;
    }

    public void Show(AppCastItem info)
    {
        Info = info;
        OnPropertyChanged(nameof(NotesText));
        OnPropertyChanged(nameof(HasNotes));
        OnPropertyChanged(nameof(VersionText));
        OnPropertyChanged(nameof(ReleaseNotesUrl));
    }

    [RelayCommand]
    private void OpenReleaseNotes() => ExternalLinks.TryOpenWeb(ReleaseNotesUrl);

    [RelayCommand]
    private async Task Download()
    {
        if (Info is not null)
        {
            await _onDownload(Info);
        }

        _requestClose();
    }

    [RelayCommand]
    private void NotNow() => _requestClose();

    [ObservableProperty]
    private bool _dontCheckOnStartup;

    partial void OnDontCheckOnStartupChanged(bool value)
    {
        using var context = PaperbunkrDb.CreateContext();
        var settings = context.GetOrCreateAppSettings();
        settings.CheckForUpdatesOnStartup = !value;
        context.SaveChanges();
    }
}
