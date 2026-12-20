using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.ComicVine.Scraping;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed class ScrapeFieldRow(ScrapeFieldToggle toggle, FieldSourceChoice? source)
{
    public ScrapeFieldToggle Toggle { get; } = toggle;

    public FieldSourceChoice? Source { get; } = source;

    public string Name => Toggle.Name;

    public bool HasSource => Source is not null;
}

public sealed record StrictnessSample(string Name, int Score, string Verdict, bool Applies, bool CloseCall)
{
    public bool Asks => !Applies && !CloseCall;
}

public sealed partial class OrganizeScrapeSettingsViewModel
{
    public ObservableCollection<ScrapeFieldRow> FieldRows { get; } = new();

    public ObservableCollection<StrictnessSample> StrictnessSamples { get; } = new();

    public bool IsProviderMetron => DefaultProviderText == "Metron";

    public bool IsProviderComicVine => DefaultProviderText == "ComicVine";

    public bool IsProviderVerseDb => DefaultProviderText == "VerseDB";

    private void InitPipeline()
    {
        foreach (var toggle in FieldToggles)
        {
            FieldRows.Add(new ScrapeFieldRow(toggle, FieldSources.FirstOrDefault(s => s.Field == toggle.Field)));
        }

        RefreshStrictnessSamples();
    }

    partial void OnDefaultProviderTextChanged(string value)
    {
        OnPropertyChanged(nameof(IsProviderMetron));
        OnPropertyChanged(nameof(IsProviderComicVine));
        OnPropertyChanged(nameof(IsProviderVerseDb));
    }

    partial void OnStrictnessTextChanged(string value) => RefreshStrictnessSamples();

    [RelayCommand]
    private void SelectProvider(string? name)
    {
        if (!string.IsNullOrEmpty(name))
        {
            DefaultProviderText = name;
        }
    }

    private void RefreshStrictnessSamples()
    {
        int threshold = ParseStrictness(StrictnessText) switch
        {
            ScrapeStrictness.Lenient => 70,
            ScrapeStrictness.Strict => 90,
            _ => 80,
        };

        StrictnessSamples.Clear();
        var samples = new (string Name, int Score)[]
        {
            ("Saga (2012-)", 96),
            ("Saga (2018-2019, Panini)", 84),
            ("Saga Special", 72),
            ("Saga of the Swamp Thing", 48),
        };
        for (int i = 0; i < samples.Length; i++)
        {
            var (name, score) = samples[i];
            bool applies = i == 0 && score >= threshold;
            bool close = !applies && score >= threshold;
            StrictnessSamples.Add(new StrictnessSample(name, score, applies ? "Applies" : close ? "Close call" : "Asks you", applies, close));
        }
    }
}
