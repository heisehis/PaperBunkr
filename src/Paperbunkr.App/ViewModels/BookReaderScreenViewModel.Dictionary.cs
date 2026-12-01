using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Services;
using Paperbunkr.App.Services.Dictionary;

namespace Paperbunkr.App.ViewModels;

public partial class BookReaderScreenViewModel
{
    private string _selectedText = string.Empty;
    private bool _seedingLookUpSetting;

    public DictionaryDataService DictionaryData { get; set; } = new();

    internal Func<string, DictionaryResult?>? OfflineLookup { get; set; }

    internal Func<string, Task<DictionaryResult?>>? OnlineLookup { get; set; }

    internal Func<IProgress<double>, Task>? DownloadDictionary { get; set; }

    public ObservableCollection<DictionaryPosGroup> LookUpGroups { get; } = new();

    [ObservableProperty]
    private bool _canLookUp;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotLookingUp))]
    private bool _isLookingUp;

    public bool IsNotLookingUp => !IsLookingUp;

    [ObservableProperty]
    private string _lookUpWord = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLookUpStatus))]
    private string _lookUpStatus = string.Empty;

    public bool HasLookUpStatus => !string.IsNullOrWhiteSpace(LookUpStatus);

    [ObservableProperty]
    private bool _offerDictionaryDownload;

    [ObservableProperty]
    private bool _isDownloadingDictionary;

    [ObservableProperty]
    private double _dictionaryProgress;

    [ObservableProperty]
    private bool _offerOnlineLookUp;

    [ObservableProperty]
    private bool _lookUpOnline;

    partial void OnLookUpOnlineChanged(bool value)
    {
        if (!_seedingLookUpSetting)
        {
            SaveAidSetting(a => a.BookReaderLookUpOnline = value);
        }
    }

    partial void OnIsHighlightPopupOpenChanged(bool value)
    {
        if (!value)
        {
            ResetLookUp();
        }
    }

    private void SeedLookUp(Paperbunkr.Data.Entities.AppSettings appSettings)
    {
        _seedingLookUpSetting = true;
        LookUpOnline = appSettings.BookReaderLookUpOnline;
        _seedingLookUpSetting = false;
    }

    private void ResetLookUp()
    {
        IsLookingUp = false;
        LookUpGroups.Clear();
        LookUpStatus = string.Empty;
        OfferDictionaryDownload = false;
        OfferOnlineLookUp = false;
        IsDownloadingDictionary = false;
    }

    private void UpdateLookUpState(string selectedText)
    {
        ResetLookUp();
        _selectedText = selectedText;
        CanLookUp = DictionaryLookup.Normalize(selectedText) is not null;
    }

    [RelayCommand]
    private async Task LookUpAsync()
    {
        string? word = DictionaryLookup.Normalize(_selectedText);
        if (word is null)
        {
            return;
        }

        LookUpWord = word;
        LookUpGroups.Clear();
        LookUpStatus = string.Empty;
        OfferDictionaryDownload = false;
        OfferOnlineLookUp = false;
        IsLookingUp = true;

        bool englishOrUnknown = string.IsNullOrWhiteSpace(BookLanguage) || BookLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        if (!englishOrUnknown)
        {
            LookUpStatus = "No offline dictionary for this language.";
            OfferOnlineLookUp = LookUpOnline;
            return;
        }

        var lookup = OfflineLookup;
        if (lookup is null && !DictionaryData.IsInstalled)
        {
            LookUpStatus = "The offline dictionary is not downloaded yet (about 12 MB, from Princeton WordNet).";
            OfferDictionaryDownload = true;
            return;
        }

        DictionaryResult? result;
        try
        {
            result = await Task.Run(() => lookup is not null ? lookup(word) : LookUpInDownloadedFile(word));
        }
        catch (Exception ex)
        {
            LookUpStatus = $"The dictionary could not be read: {ex.Message}";
            return;
        }

        ShowResult(result);
    }

    private DictionaryResult? LookUpInDownloadedFile(string word)
    {
        using var db = DictionaryDatabase.Open(DictionaryData.DatabasePath);
        return db.AsLookup().Lookup(word);
    }

    private void ShowResult(DictionaryResult? result)
    {
        LookUpGroups.Clear();
        if (result is null)
        {
            LookUpStatus = "No definition found.";
            OfferOnlineLookUp = LookUpOnline;
            return;
        }

        LookUpStatus = result.Lemma == result.Word ? string.Empty : $"Form of “{result.Lemma}”";
        foreach (var group in result.Groups)
        {
            LookUpGroups.Add(group);
        }
    }

    [RelayCommand]
    private async Task LookUpOnlineNowAsync()
    {
        if (!LookUpOnline || string.IsNullOrWhiteSpace(LookUpWord))
        {
            return;
        }

        OfferOnlineLookUp = false;
        LookUpStatus = "Looking up online…";
        var online = OnlineLookup ?? (word => new OnlineDictionaryClient().LookupAsync(word));
        ShowResult(await online(LookUpWord));
    }

    [RelayCommand]
    private async Task DownloadDictionaryAsync()
    {
        IsDownloadingDictionary = true;
        OfferDictionaryDownload = false;
        DictionaryProgress = 0;
        LookUpStatus = "Downloading the dictionary…";
        try
        {
            var progress = new Progress<double>(p => DictionaryProgress = p);
            await (DownloadDictionary is { } download ? download(progress) : DictionaryData.DownloadAsync(progress));
        }
        catch (Exception ex)
        {
            IsDownloadingDictionary = false;
            LookUpStatus = $"The download failed: {ex.Message}";
            OfferDictionaryDownload = true;
            return;
        }

        IsDownloadingDictionary = false;
        await LookUpAsync();
    }

    [RelayCommand]
    private void BackFromLookUp() => IsLookingUp = false;

    public bool TryLookUpSelection()
    {
        if (!IsHighlightPopupOpen || !CanLookUp)
        {
            return false;
        }

        _ = LookUpAsync();
        return true;
    }
}
