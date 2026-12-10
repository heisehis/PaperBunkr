using Paperbunkr.Data.ComicVine.Scraping;

namespace Paperbunkr.Data.Tests.ComicVine;

public sealed class MatchScoreCalculatorTests
{
    private static ComicVineVolumeSearchResult Candidate(
        string name = "Batman", string? publisher = "DC Comics", int? countOfIssues = 50, string? startYear = "1990") =>
        new(1, name, startYear, publisher, countOfIssues, null);

    [Theory]
    [InlineData("Batman", "Batman", 5)]
    [InlineData("Batman Returns", "Batman", 4)]
    [InlineData("Batman", "Batman Returns", 4)]
    [InlineData("Superman", "Batman", -2)]
    public void NameScore_word_overlap(string bookSeries, string candidateName, double expectedNameScoreContribution)
    {
        double score = MatchScoreCalculator.Compute(bookSeries, null, null, null, Candidate(name: candidateName, publisher: null, countOfIssues: null, startYear: "2000"), false, currentYear: 2000);
        Assert.Equal(expectedNameScoreContribution + 100, score);
    }

    [Fact]
    public void PriorScore_adds_flat_seven_when_previously_chosen()
    {
        double withoutPrior = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: null), wasPreviouslyChosenForSimilarBook: false, currentYear: 2024);
        double withPrior = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: null), wasPreviouslyChosenForSimilarBook: true, currentYear: 2024);

        Assert.Equal(7, withPrior - withoutPrior);
    }

    [Theory]
    [InlineData("Panini Comics")]
    [InlineData("Marvel Italia")]
    [InlineData("Marvel UK")]
    [InlineData("Abril")]
    public void PublisherScore_penalizes_mirror_reprint_publishers(string mirrorPublisher)
    {
        double mirrored = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: mirrorPublisher, countOfIssues: null, startYear: null), false, 2024);
        double normal = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: "DC Comics", countOfIssues: null, startYear: null), false, 2024);

        Assert.Equal(-6, mirrored - normal);
    }

    [Fact]
    public void BookScore_is_always_100_for_a_series_with_more_than_100_issues_even_if_the_number_seems_too_high()
    {
        double score = MatchScoreCalculator.Compute("Batman", null, "9999", null, Candidate(publisher: null, countOfIssues: 500, startYear: null), false, 2024);
        Assert.Equal(5 + 100 - 1, score);
    }

    [Fact]
    public void BookScore_is_100_when_the_issue_number_plausibly_fits_within_the_count()
    {
        double score = MatchScoreCalculator.Compute("Batman", null, "10", null, Candidate(publisher: null, countOfIssues: 20, startYear: null), false, 2024);
        Assert.Equal(5 + 100 - 1, score);
    }

    [Fact]
    public void BookScore_is_negative_100_when_the_issue_number_exceeds_the_count()
    {
        double score = MatchScoreCalculator.Compute("Batman", null, "50", null, Candidate(publisher: null, countOfIssues: 20, startYear: null), false, 2024);
        Assert.Equal(5 - 100 - 1, score);
    }

    [Fact]
    public void YearScore_is_negative_100_when_the_book_has_a_year_but_the_series_does_not()
    {
        double withBookYear = MatchScoreCalculator.Compute("Batman", null, null, 1990, Candidate(publisher: null, countOfIssues: null, startYear: null), false, 2024);
        double withoutBookYear = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: null), false, 2024);

        Assert.Equal(-100, withBookYear - withoutBookYear);
    }

    [Fact]
    public void YearScore_is_negative_500_when_the_series_starts_after_the_books_year()
    {
        double seriesAfterBook = MatchScoreCalculator.Compute("Batman", null, null, 1980, Candidate(publisher: null, countOfIssues: null, startYear: "2000"), false, 2024);
        double seriesNotAfterBook = MatchScoreCalculator.Compute("Batman", null, null, 2010, Candidate(publisher: null, countOfIssues: null, startYear: "2000"), false, 2024);

        Assert.Equal(-500, seriesAfterBook - seriesNotAfterBook);
    }

    [Fact]
    public void YearScore_does_not_penalize_a_series_that_starts_the_year_after_the_book()
    {
        double nextYear = MatchScoreCalculator.Compute("Avengers", null, null, 2026, Candidate(name: "Avengers", publisher: null, countOfIssues: null, startYear: "2027"), false, 2026);
        double twoYearsLater = MatchScoreCalculator.Compute("Avengers", null, null, 2025, Candidate(name: "Avengers", publisher: null, countOfIssues: null, startYear: "2027"), false, 2026);

        Assert.Equal(105.01, nextYear, precision: 6);
        Assert.Equal(-500, twoYearsLater - nextYear);
    }

    [Fact]
    public void A_new_run_dated_by_its_cover_outranks_the_previous_run_for_a_book_dated_by_its_on_sale_year()
    {
        var newRun = Candidate(name: "Avengers", publisher: "Marvel", countOfIssues: 1, startYear: "2027");
        var previousRun = Candidate(name: "Avengers", publisher: "Marvel", countOfIssues: 36, startYear: "2023");

        double newScore = MatchScoreCalculator.Compute("Avengers", null, "1", 2026, newRun, false, 2026);
        double previousScore = MatchScoreCalculator.Compute("Avengers", null, "1", 2026, previousRun, false, 2026);

        Assert.True(newScore > previousScore);
    }

    [Fact]
    public void RecencyScore_favors_a_series_year_closer_to_the_current_year()
    {
        double olderSeries = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: "1950"), false, currentYear: 2024);
        double newerSeries = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: "2020"), false, currentYear: 2024);

        Assert.True(newerSeries > olderSeries);
    }

    [Fact]
    public void RecencyScore_defaults_to_a_flat_negative_one_when_the_series_year_is_unknown()
    {
        double unknownYear = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: null), false, currentYear: 2024);
        Assert.Equal(5 + 100 - 1, unknownYear);
    }

    [Fact]
    public void NameScore_apostrophe_is_stripped_not_a_split_point()
    {
        double score = MatchScoreCalculator.Compute("Don't Fear the Reaper", null, null, null,
            Candidate(name: "Dont Fear the Reaper", publisher: null, countOfIssues: null, startYear: "2000"), false, currentYear: 2000);
        Assert.Equal(20 + 100, score);
    }

    [Theory]
    [InlineData("Giant-Sized X-Men", "Giant Size X-Men", 4)]
    [InlineData("Giant Sized X-Men", "Giant Size X-Men", 4)]
    [InlineData("King-Sized Annual", "King Size Annual", 3)]
    [InlineData("One-Shot Special", "One Shot Special", 3)]
    public void NameScore_canonicalizes_giant_king_sized_and_one_shot(string bookSeries, string candidateName, int expectedFullMatchWordCount)
    {
        double score = MatchScoreCalculator.Compute(bookSeries, null, null, null,
            Candidate(name: candidateName, publisher: null, countOfIssues: null, startYear: "2000"), false, currentYear: 2000);
        Assert.Equal(expectedFullMatchWordCount * 5 + 100, score);
    }

    [Fact]
    public void NameScore_underscore_is_not_a_split_point()
    {
        double score = MatchScoreCalculator.Compute("some_word", null, null, null,
            Candidate(name: "some_word", publisher: null, countOfIssues: null, startYear: "2000"), false, currentYear: 2000);
        Assert.Equal(5 + 100, score);
    }

    [Fact]
    public void BookScore_handles_fractional_issue_numbers()
    {
        double plausible = MatchScoreCalculator.Compute("Batman", null, "5.5", null, Candidate(publisher: null, countOfIssues: 10, startYear: null), false, 2024);
        double implausible = MatchScoreCalculator.Compute("Batman", null, "55.5", null, Candidate(publisher: null, countOfIssues: 10, startYear: null), false, 2024);

        Assert.Equal(5 + 100 - 1, plausible);
        Assert.Equal(5 - 100 - 1, implausible);
    }

    [Fact]
    public void YearScore_treats_an_out_of_range_book_year_as_absent()
    {
        double garbageYear = MatchScoreCalculator.Compute("Batman", null, null, 31337, Candidate(publisher: null, countOfIssues: null, startYear: null), false, 2024);
        double noYear = MatchScoreCalculator.Compute("Batman", null, null, null, Candidate(publisher: null, countOfIssues: null, startYear: null), false, 2024);

        Assert.Equal(noYear, garbageYear);
    }

    [Fact]
    public void YearScore_treats_an_out_of_range_series_year_as_absent()
    {
        double garbageSeriesYear = MatchScoreCalculator.Compute("Batman", null, null, 1990, Candidate(publisher: null, countOfIssues: null, startYear: "50"), false, 2024);
        double noSeriesYear = MatchScoreCalculator.Compute("Batman", null, null, 1990, Candidate(publisher: null, countOfIssues: null, startYear: null), false, 2024);
        double recencyDeltaOnly = RecencyOnly(seriesYear: 50, currentYear: 2024) - RecencyOnly(seriesYear: null, currentYear: 2024);

        Assert.Equal(recencyDeltaOnly, garbageSeriesYear - noSeriesYear, precision: 6);
    }

    public static TheoryData<string, string?, string?, int?, string, string?, int?, string?, bool> ExplainCases => new()
    {
        { "Batman", null, null, null, "Batman", "DC Comics", 50, "1990", false },
        { "Batman Returns", null, "10", 2000, "Batman", "Panini Comics", 20, "2000", true },
        { "Superman", "Annual", "50", 1980, "Batman Annual", null, 20, "2000", false },
        { "Batman", null, "9999", 1990, "Batman", null, 500, null, false },
        { "Giant-Sized X-Men", null, "5.5", 2026, "Giant Size X-Men", "Marvel", 10, "2027", false },
        { "Batman", null, "1", 31337, "Batman", null, null, "50", false },
    };

    [Theory]
    [MemberData(nameof(ExplainCases))]
    public void Explain_total_is_exactly_what_Compute_returns(string book, string? format, string? number, int? year, string name, string? publisher, int? count, string? startYear, bool prior)
    {
        var candidate = new ComicVineVolumeSearchResult(1, name, startYear, publisher, count, null);
        var explained = MatchScoreCalculator.Explain(book, format, number, year, candidate, prior, 2026);

        Assert.Equal(MatchScoreCalculator.Compute(book, format, number, year, candidate, prior, 2026), explained.Total);
        Assert.Equal(explained.Reasons.Sum(r => r.Points), explained.Total);
    }

    [Fact]
    public void Explain_names_each_rule_that_fired_for_a_run_that_cannot_hold_the_book()
    {
        var newRun = new ComicVineVolumeSearchResult(1, "Avengers", "2027", "Marvel", 3, null);

        var explained = MatchScoreCalculator.Explain("Avengers", null, "30", 2024, newRun, false, 2026);

        Assert.True(explained.IsUnlikely);
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.Name, Points: 5, Text: "Name matches" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.IssueBeyondCount, Points: -100, Text: "Only 3 issues, this is #30" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.SeriesStartsAfterBook, Points: -500, Text: "Starts 2027, after this book's 2024" });
    }

    [Fact]
    public void Explain_shows_the_cover_date_allowance_and_the_issue_fit_for_a_likely_run()
    {
        var newRun = new ComicVineVolumeSearchResult(1, "Avengers", "2027", "Marvel", 3, null);

        var explained = MatchScoreCalculator.Explain("Avengers", null, "1", 2026, newRun, false, 2026);

        Assert.False(explained.IsUnlikely);
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.IssueFits, Points: 100, Text: "#1 fits in 3 issues" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.CoverDateLead, Points: 0, Text: "Starts 2027, a year after this book's 2026: allowed, cover dates run ahead" });
    }

    [Theory]
    [InlineData("Avengers Academy", "Name: 1 of 1 words match, 1 extra", 4)]
    [InlineData("Uncanny X-Men", "Name: 1 of 2 words match, 2 extra", 2)]
    public void Explain_describes_a_partial_name_match(string candidateName, string expectedText, double expectedPoints)
    {
        string book = candidateName == "Avengers Academy" ? "Avengers" : "X-Factor";
        var explained = MatchScoreCalculator.Explain(book, null, null, null, new ComicVineVolumeSearchResult(1, candidateName, "2010", null, null, null), false, 2026);

        var name = Assert.Single(explained.Reasons, r => r.Kind == ScoreReasonKind.Name);
        Assert.Equal(expectedText, name.Text);
        Assert.Equal(expectedPoints, name.Points);
    }

    [Fact]
    public void Explain_names_a_missing_start_year_a_long_run_a_reprint_publisher_and_a_prior_pick()
    {
        var explained = MatchScoreCalculator.Explain("Batman", null, "700", 2010, new ComicVineVolumeSearchResult(1, "Batman", null, "Panini Comics", 713, null), true, 2026);

        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.SeriesHasNoYear, Points: -100, Text: "No start year listed" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.IssueFits, Text: "Long run (713 issues)" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.MirrorPublisher, Points: -6, Text: "Panini Comics is a reprint publisher" });
        Assert.Contains(explained.Reasons, r => r is { Kind: ScoreReasonKind.PreviouslyChosen, Points: 7 });
    }

    [Theory]
    [InlineData(ComicFormatKind.TradePaperback, "Batman TPB", 15, "Same format (trade paperback)")]
    [InlineData(ComicFormatKind.TradePaperback, "Batman", -5, "Single-issue run for a collected edition")]
    [InlineData(ComicFormatKind.Regular, "Batman Annual", -15, "Different format: annual vs this book's single issues")]
    public void Format_agreement_becomes_a_reason(ComicFormatKind book, string candidateName, double points, string text)
    {
        var reason = ComicFormatHints.AgreementReason(book, candidateName);

        Assert.NotNull(reason);
        Assert.Equal(points, reason!.Points);
        Assert.Equal(text, reason.Text);
        Assert.Null(ComicFormatHints.AgreementReason(ComicFormatKind.Regular, "Batman"));
    }

    private static double RecencyOnly(int? seriesYear, int currentYear) => seriesYear.HasValue ? -(currentYear - seriesYear.Value) / 100.0 : -1.0;
}
