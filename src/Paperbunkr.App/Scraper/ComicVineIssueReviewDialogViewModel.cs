using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data.ComicVine.Scraping;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.Scraper;

public sealed partial class ComicVineIssueCandidateViewModel : ObservableObject
{
    private readonly Action<ComicVineIssueCandidateViewModel> _select;

    public ComicVineIssueSummary Issue { get; }

    public ComicVineCoverCarouselViewModel CoverCarousel { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string DisplayLabel => string.IsNullOrWhiteSpace(Issue.Name) ? $"#{Issue.IssueNumber ?? "?"}" : $"#{Issue.IssueNumber ?? "?"} - {Issue.Name}";

    public string? CoverImageUrl => Issue.ImageUrl;

    public string NaturalSortKey
    {
        get
        {
            var key = ComicVineIssueReviewDialogViewModel.NaturalKey(Issue.IssueNumber);
            const string delimiter = "";
            const double numberOffset = 1_000_000;
            string numberPart = key.Number is double n
                ? (n + numberOffset).ToString("00000000.000", System.Globalization.CultureInfo.InvariantCulture)
                : " ";
            return $"{key.Prefix}{delimiter}{numberPart}{delimiter}{key.Suffix}";
        }
    }

    public ComicVineIssueCandidateViewModel(ComicVineIssueSummary issue, Action<ComicVineIssueCandidateViewModel> select,
        IDictionary<string, string>? coverSelectionMemory = null, string coverMemoryScope = "ComicVine")
    {
        Issue = issue;
        _select = select;
        CoverCarousel = new ComicVineCoverCarouselViewModel(coverSelectionMemory);
        CoverCarousel.SetCovers(new[] { issue.ImageUrl }.Concat(issue.AlternateCoverUrls), $"{coverMemoryScope}:issue:{issue.Id}");
    }

    [RelayCommand]
    private void Select() => _select(this);
}

public sealed partial class ComicVineIssueReviewDialogViewModel : ObservableObject
{
    private readonly Action<ComicVineIssueReviewResult> _resolve;
    private readonly Action? _markPermanentlySkipped;
    private readonly IDictionary<string, string> _coverSelectionMemory;
    private readonly string _coverMemoryScope;

    public string BookLabel { get; }

    public bool ReadOnlyPeek { get; }

    public bool ShowCovers { get; }

    public bool ShowCoverCarousel => ShowCovers && SelectedCandidate?.CoverCarousel.HasAlternates == true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkipLabel))]
    private bool _isCtrlHeldOverSkip;

    public string SkipLabel => IsCtrlHeldOverSkip ? "Skip (always)" : "Skip";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private ComicVineIssueCandidateViewModel? _selectedCandidate;

    public ObservableCollection<ComicVineIssueCandidateViewModel> Candidates { get; } = new();

    public ComicVineIssueReviewDialogViewModel(
        string bookLabel,
        IReadOnlyList<ComicVineIssueSummary> issues,
        ComicVineIssueSummary? preSelected,
        bool readOnlyPeek,
        Action<ComicVineIssueReviewResult> resolve,
        bool showCovers = true,
        Action? markPermanentlySkipped = null,
        IDictionary<string, string>? coverSelectionMemory = null,
        string coverMemoryScope = "ComicVine")
    {
        BookLabel = bookLabel;
        ReadOnlyPeek = readOnlyPeek;
        ShowCovers = showCovers;
        _resolve = resolve;
        _markPermanentlySkipped = markPermanentlySkipped;
        _coverSelectionMemory = coverSelectionMemory ?? new Dictionary<string, string>(StringComparer.Ordinal);
        _coverMemoryScope = coverMemoryScope;

        ComicVineIssueCandidateViewModel? toSelect = null;
        foreach (ComicVineIssueSummary issue in issues.OrderBy(i => NaturalKey(i.IssueNumber), NaturalKeyComparer.Instance))
        {
            var vm = new ComicVineIssueCandidateViewModel(issue, Select, _coverSelectionMemory, _coverMemoryScope);
            Candidates.Add(vm);
            if (preSelected is not null && issue.Id == preSelected.Id)
            {
                toSelect = vm;
            }
        }

        Select(toSelect ?? Candidates.FirstOrDefault());
    }

    private void Select(ComicVineIssueCandidateViewModel? candidate) => SelectedCandidate = candidate;

    partial void OnSelectedCandidateChanged(ComicVineIssueCandidateViewModel? oldValue, ComicVineIssueCandidateViewModel? newValue)
    {
        foreach (ComicVineIssueCandidateViewModel c in Candidates)
        {
            c.IsSelected = ReferenceEquals(c, newValue);
        }

        OnPropertyChanged(nameof(ShowCoverCarousel));
    }

    private bool CanConfirm() => SelectedCandidate is not null;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm() => _resolve(ComicVineIssueReviewResult.Confirmed(SelectedCandidate!.Issue));

    [RelayCommand]
    private void Skip() => _resolve(ComicVineIssueReviewResult.Skipped);

    [RelayCommand]
    private void SkipPermanently()
    {
        _markPermanentlySkipped?.Invoke();
        _resolve(ComicVineIssueReviewResult.Skipped);
    }

    [RelayCommand]
    private void GoBack() => _resolve(ComicVineIssueReviewResult.WentBack);

    [RelayCommand]
    private void Close() => _resolve(ComicVineIssueReviewResult.WentBack);

    internal static (string Prefix, double? Number, string Suffix) NaturalKey(string? raw)
    {
        string s = (raw ?? string.Empty).Trim();

        Match fracMatch = UnicodeFractionPattern.Match(s);
        if (fracMatch.Success)
        {
            double intPart = fracMatch.Groups["int"].Success && fracMatch.Groups["int"].Value.Length > 0
                ? double.Parse(fracMatch.Groups["int"].Value, CultureInfo.InvariantCulture)
                : 0;
            double value = intPart + UnicodeFractions[fracMatch.Groups["frac"].Value];
            return (string.Empty, fracMatch.Groups["neg"].Success ? -value : value, string.Empty);
        }

        Match numberMatch = LeadingNumberPattern.Match(s);
        if (!numberMatch.Success)
        {
            return (s.ToLowerInvariant(), null, string.Empty);
        }

        string prefix = s[..numberMatch.Index].Trim().ToLowerInvariant();
        string suffix = s[(numberMatch.Index + numberMatch.Length)..].Trim().ToLowerInvariant();
        double number = double.Parse(numberMatch.Value, CultureInfo.InvariantCulture);
        return (prefix, number, suffix);
    }

    private static readonly Regex UnicodeFractionPattern = new(@"^\s*(?<neg>-)?\s*(?<int>\d*)\s*(?<frac>[⅛⅙⅕¼⅓⅜⅖½⅗⅝⅔¾⅘⅚⅞])", RegexOptions.Compiled);
    private static readonly Regex LeadingNumberPattern = new(@"-?\d+(?:\.\d+)?", RegexOptions.Compiled);

    private static readonly Dictionary<string, double> UnicodeFractions = new()
    {
        ["⅛"] = 1.0 / 8, ["⅙"] = 1.0 / 6, ["⅕"] = 0.2, ["¼"] = 0.25, ["⅓"] = 1.0 / 3,
        ["⅜"] = 3.0 / 8, ["⅖"] = 0.4, ["½"] = 0.5, ["⅗"] = 0.6, ["⅝"] = 5.0 / 8,
        ["⅔"] = 2.0 / 3, ["¾"] = 0.75, ["⅘"] = 0.8, ["⅚"] = 5.0 / 6, ["⅞"] = 7.0 / 8,
    };

    internal sealed class NaturalKeyComparer : IComparer<(string Prefix, double? Number, string Suffix)>
    {
        public static readonly NaturalKeyComparer Instance = new();

        public int Compare((string Prefix, double? Number, string Suffix) x, (string Prefix, double? Number, string Suffix) y)
        {
            int prefix = string.CompareOrdinal(x.Prefix, y.Prefix);
            if (prefix != 0)
            {
                return prefix;
            }

            int number = Nullable.Compare(x.Number, y.Number);
            return number != 0 ? number : string.CompareOrdinal(x.Suffix, y.Suffix);
        }
    }
}
