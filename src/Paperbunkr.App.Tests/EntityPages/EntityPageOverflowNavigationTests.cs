using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using Paperbunkr.App.Services;
using Paperbunkr.App.Views;
using Paperbunkr.App.Views.EntityPages;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.App.ViewModels.EntityPages;
using static Paperbunkr.App.Tests.FocusTestHarness;
using Paperbunkr.Data.Credentials;

namespace Paperbunkr.App.Tests.EntityPages;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EntityPageOverflowNavigationTests : IDisposable
{
    private readonly string? _oldPath = PaperbunkrDbContext.DatabasePathOverride;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"pb_entity_overflow_{Guid.NewGuid():N}");
    private readonly int _characterId;
    private readonly int _creatorId;

    private PaperbunkrDbContext Context() => new(new DbContextOptionsBuilder<PaperbunkrDbContext>()
        .UseSqlite($"Data Source={Path.Combine(_folder, "library.db")}").Options);

    public EntityPageOverflowNavigationTests()
    {
        Directory.CreateDirectory(_folder);
        PaperbunkrDbContext.DatabasePathOverride = Path.Combine(_folder, "library.db");
        using var context = Context();
        context.Database.EnsureCreated();
        EntityIndexSync.RebuildAll(context);
        var character = new Character { Name = "Route Test Character" };
        context.Characters.Add(character);
        var creator = new Creator { Name = "Career Route Test", Description = "Source-labelled biography" };
        context.Creators.Add(creator);
        context.SaveChanges();
        _characterId = character.Id;
        _creatorId = creator.Id;
        CredentialStore.Set(context, "ComicVine", CredentialKind.ApiKey, "character-sheet-test-key");
        context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
        {
            EntityKind = ComicMetadataEntityKind.Character,
            EntityId = _characterId,
            Provider = ComicProvider.ComicVine,
            ExternalId = "12345",
        });
        context.EntityFacts.AddRange(
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power, Value = "Weather control", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power, Value = "Flight", Position = 1, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power, Value = "Route sense", Detail = "41", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.ComicVine },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power, Value = "Night sight", Detail = "42", Position = 1, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.ComicVine },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power, Value = "Route sense", Detail = "43", Position = 2, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.ComicVine },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Ability, Value = "Binding signature", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Height, Value = "168 cm", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Team, Value = "X-Men", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Team, Value = "Fantastic Four", Position = 1, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Member, Value = "Field Operative", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Team, Value = "X-Force", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB });
        context.EntityFacts.AddRange(
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Creator, Value = "Larry Lieber", Position = 0, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Creator, Value = "Don Heck", Position = 1, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron },
            new EntityFact { Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Creator, Value = "Stan Lee", Position = 2, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron });
        context.EntityFacts.AddRange(
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Role, Value = "Writer", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Gender, Value = "Nonbinary", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.BirthDate, Value = "1980-03-04", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Alias, Value = "R. Vale", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.LocalizedName, Value = "R. Val", LanguageCode = "fr", IsOriginalLanguage = false, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.OriginalLanguage, Value = "en", LanguageCode = "en", IsOriginalLanguage = true, SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Award, Value = "Ink Award", Detail = "2022", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Link, Value = "https://creator.test", Detail = "Website", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB },
            new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Description, Value = "Source-labelled biography", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB });
        context.EntityFacts.Add(new EntityFact { Kind = ComicMetadataEntityKind.Creator, EntityId = _creatorId, FactKind = EntityFactKind.Debut,
            Value = "First Published Work", Detail = "1990-01-01", SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.Metron });
        context.SaveChanges();
        var createdCharacters = Enumerable.Range(1, 6)
            .Select(index => new Character { Name = $"Created Test Character {index}" }).ToArray();
        context.Characters.AddRange(createdCharacters);
        context.SaveChanges();
        context.EntityFacts.AddRange(createdCharacters.Select(character => new EntityFact
        {
            Kind = ComicMetadataEntityKind.Character,
            EntityId = character.Id,
            FactKind = EntityFactKind.Creator,
            Value = "Career Route Test",
            SourceKind = EntityFactSourceKind.ExistingLegacy,
        }));
        context.EntityFacts.Add(new EntityFact
        {
            Kind = ComicMetadataEntityKind.Character,
            EntityId = _characterId,
            FactKind = EntityFactKind.AppearanceCount,
            Value = "5400",
            Count = 5400,
            SourceKind = EntityFactSourceKind.Provider,
            SourceProvider = ComicProvider.VerseDB,
        });
        context.EntityCatalogIssues.Add(new EntityCatalogIssue
        {
            Kind = ComicMetadataEntityKind.Character,
            EntityId = _characterId,
            Provider = ComicProvider.Metron,
            ExternalIssueId = 88001,
            ExternalSeriesId = 880,
            SeriesName = "Route Test Series",
            Number = "1",
            CoverDate = new DateTime(2020, 1, 1),
        });
        context.SaveChanges();
    }

    public void Dispose()
    {
        PaperbunkrDbContext.DatabasePathOverride = _oldPath;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    private MetadataEntityDetailScreenViewModel Page() => new(() => { }, _ => { }, _ => { }, Context,
        (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));

    private void Load(MetadataEntityDetailScreenViewModel page)
    {
        page.Load(ComicMetadataEntityKind.Character, _characterId);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Null(page.ErrorMessage);
    }

    [Fact]
    public void FactOverflow_RequestsTheSettledTabAndCompleteSection()
    {
        var page = Page();
        Load(page);
        Assert.Equal("Route Test Character", page.Name);
        var comicVinePowers = Assert.Single(page.ComicVineStoryFactRows, row => row.Label == "Powers");
        Assert.Equal("Route sense · Night sight", comicVinePowers.Value);
        Assert.Null(comicVinePowers.Detail);
        Assert.Equal(nameof(ComicProvider.ComicVine), comicVinePowers.SourceProvider);
        Assert.DoesNotContain(page.ComicVineStoryFactRows, row => row.Value == "Flight");
        Assert.Contains(page.VerseDbStoryFactRows, row => row.Value == "Binding signature");
        Assert.Contains(page.VerseDbStoryFactRows, row => row.Value == "168 cm");
        Assert.DoesNotContain(page.VerseDbStoryFactRows, row => row.Label == "Powers");
        Assert.Contains(page.CardRows, row => row.Label == "Powers");
        Assert.DoesNotContain(page.CardRows, row => row.Label is "Teams" or "Members");
        Assert.Equal("Route sense, Night sight", page.CardRows.Single(row => row.Label == "Powers").Value);
        Assert.DoesNotContain(page.CardRows, row => row.Label is "Abilities" or "Weaknesses" or "Height" or "Appearance count");
        Assert.DoesNotContain(page.FactGroups, group => group.Title == "Members");
        Assert.Equal(new[] { "X-Men", "+1" }, page.FactGroups.Single(group => group.Title == "Teams").Chips.Select(chip => chip.Label));
        EntitySectionNavigationRequestedEventArgs? requested = null;
        page.SectionNavigationRequested += (_, args) => requested = args;

        var more = page.FactGroups.Single(group => group.Title == "Powers").Chips[^1];
        more.Command!.Execute(null);

        Assert.Equal(EntityTabIds.Overview, requested?.TabId);
        Assert.Equal(EntitySectionIds.StoryFacts, requested?.SectionId);
        Assert.DoesNotContain(page.ProfileFactRows, row => row.SourceProvider == nameof(ComicProvider.ComicVine));
        var count = Assert.Single(page.VerseDbStoryFactRows, row => row.Label == "Appearances");
        Assert.Equal(5400, count.Count);
        Assert.Equal(5400.ToString("N0", System.Globalization.CultureInfo.CurrentCulture), count.DisplayValue);

        var teamMore = page.FactGroups.Single(group => group.Title == "Teams").Chips[^1];
        teamMore.Command!.Execute(null);
        Assert.Equal(EntityTabIds.Connections, requested?.TabId);
        Assert.Equal(EntitySectionIds.ConnectionsFacts, requested?.SectionId);
        Assert.Contains(page.MetronConnectionFactRows, row => row.Label == "Teams" && row.Value.Contains("Fantastic Four", StringComparison.Ordinal));
        Assert.DoesNotContain(page.MetronConnectionFactRows, row => row.Value == "X-Force");
    }

    [Theory]
    [InlineData("default")]
    [InlineData("daylight")]
    [InlineData("matrix")]
    public void CharacterSheet_RoutesPowerOverflowToItsSourceSeparatedStoryBlockAtDesktopSize(string theme)
    {
        using (var context = Context())
        {
            var series = new Series { Name = "Route Test Series", ContentType = ContentType.Comic };
            context.Issues.AddRange(
                new Issue { Series = series, Number = "1", Year = 2020, PageCount = 22, LastPageRead = 22, Characters = "Route Test Character", FilePath = "C:\\fixtures\\route-1.cbz" },
                new Issue { Series = series, Number = "2", Year = 2021, PageCount = 22, LastPageRead = 8, Characters = "Route Test Character", FilePath = "C:\\fixtures\\route-2.cbz" });
            context.EntityFacts.Add(new EntityFact
            {
                Kind = ComicMetadataEntityKind.Character,
                EntityId = _characterId,
                FactKind = EntityFactKind.Debut,
                Value = "Route Test Series #1",
                Detail = "2020-01-01",
                SourceKind = EntityFactSourceKind.Provider,
                SourceProvider = ComicProvider.ComicVine,
            });
            context.EntityFacts.AddRange(Enumerable.Range(1, 130).Select(index => new EntityFact
            {
                Kind = ComicMetadataEntityKind.Character,
                EntityId = _characterId,
                FactKind = EntityFactKind.Ally,
                Value = $"Ally {index:000}",
                Position = index - 1,
                SourceKind = EntityFactSourceKind.Provider,
                SourceProvider = ComicProvider.ComicVine,
            }));
            context.EntityFacts.AddRange(Enumerable.Range(1, 15).Select(index => new EntityFact
            {
                Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = EntityFactKind.Power,
                Value = $"Power {index:00}", Position = index + 2,
                SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.ComicVine,
            }));
            foreach (var (field, value) in new[]
            {
                (EntityFactKind.Gender, "Female"), (EntityFactKind.Birthday, "August 10"),
                (EntityFactKind.Race, "Human"), (EntityFactKind.Birthplace, "New York City"),
                (EntityFactKind.Occupation, "Scientist"), (EntityFactKind.Weight, "60 kg"),
                (EntityFactKind.Citizenship, "American"), (EntityFactKind.Education, "College"),
                (EntityFactKind.EyeColor, "Brown"), (EntityFactKind.HairColor, "Black"),
                (EntityFactKind.Weakness, "Overexertion"), (EntityFactKind.Equipment, "Utility belt"),
            })
                context.EntityFacts.Add(new EntityFact
                {
                    Kind = ComicMetadataEntityKind.Character, EntityId = _characterId, FactKind = field, Value = value,
                    SourceKind = EntityFactSourceKind.Provider, SourceProvider = ComicProvider.VerseDB,
                });
            context.SaveChanges();
            EntityIndexSync.RebuildAll(context);
        }

        var page = Page();
        Theming.FoundationStyleTests.WithFoundation(theme, () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 1366, Height = 768, Content = view };
            window.Show();
            Load(page);
            Assert.True(page.ShelfCount >= 2);
            Assert.NotEmpty(page.Timeline);
            Assert.True(page.HasDebut);
            var pageScroller = view.FindControl<ScrollViewer>("PageScroller")!;
            RunLayout(window);
            pageScroller.Offset = default;
            RunLayout(window);
            Assert.Equal(0, pageScroller.Offset.Y);
            var stage = view.FindControl<Border>("Stage")!;
            Assert.True(stage.Bounds.Height > 0);
            var heroName = view.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("castName"));
            Assert.True(heroName.IsEffectivelyVisible);
            string? renderFolder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            void Capture(string fileName)
            {
                if (string.IsNullOrWhiteSpace(renderFolder)) return;
                Thread.Sleep(400);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                TestDispatcher.Drain();
                RunLayout(window);
                Directory.CreateDirectory(renderFolder);
                using var bitmap = new RenderTargetBitmap(new PixelSize(1366, 768));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(renderFolder, fileName), PngBitmapEncoderOptions.Default);
            }
            Capture($"local-preview-story-{theme}.png");

            var more = page.FactGroups.Single(group => group.Title == "Powers").Chips[^1];
            more.Command!.Execute(null);
            TestDispatcher.Drain();
            RunLayout(window);
            TestDispatcher.Drain();
            RunLayout(window);
            Assert.True(pageScroller.Offset.Y > 0);

            var target = view.FindControl<Control>(EntitySectionIds.StoryFacts);
            Assert.Equal(EntityTabIds.Overview, page.SelectedTabId);
            Assert.Same(target, TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement());
            Assert.True(page.HasVerseDbStoryFactRows);
            Assert.Equal(17, page.ProfileSheet.PowerChips.Count);
            Assert.DoesNotContain(page.ProfileSheet.PowerChips, chip => chip.Text.Contains("41", StringComparison.Ordinal));
            Assert.DoesNotContain(page.ProfileSheet.Additional, row => row.Label is "Allies" or "Enemies" or "Teams" or "Member");
            Assert.Contains(page.ComicVineStoryFactRows, row => row.Label == "Powers" && row.Value.Contains("Route sense", StringComparison.Ordinal));
            Assert.DoesNotContain(page.ComicVineStoryFactRows, row => row.Value == "Binding signature");
            Assert.Contains(page.VerseDbStoryFactRows, row => row.Value == "Binding signature");
            Assert.DoesNotContain(page.VerseDbStoryFactRows, row => row.Label == "Powers");
            Assert.True(view.FindControl<Control>("Story")!.IsEffectivelyVisible);

            var storyFacts = view.FindControl<Border>(EntitySectionIds.StoryFacts)!;
            Assert.DoesNotContain("card", storyFacts.Classes);
            var sourceDetails = view.GetVisualDescendants().OfType<Button>().Single(button => button.Content?.ToString() == "Comic book data from VerseDB");
            Assert.True(sourceDetails.IsEffectivelyVisible);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Identity" && text.IsEffectivelyVisible);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Powers and abilities" && text.IsEffectivelyVisible);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "More facts" && text.IsEffectivelyVisible);

            Capture($"local-preview-powers-{theme}.png");
            page.SelectTab(EntityTabIds.Connections);
            RunLayout(window);
            pageScroller.Offset = default;
            RunLayout(window);
            Assert.True(page.RelationshipDisplayTotal >= 130);
            Assert.InRange(page.RelationshipDisplayRows.Count, 1, MetadataEntityDetailScreenViewModel.RelationshipDisplayPageSize);
            Assert.True(page.HasMoreRelationshipDisplayRows);
            Assert.All(page.RelationshipDisplayRows, row => Assert.DoesNotContain(" · ", row.Name));
            Capture($"local-preview-connections-{theme}.png");
            var seenAllies = new HashSet<string>(page.RelationshipDisplayRows.Where(row => row.Name.StartsWith("Ally ", StringComparison.Ordinal)).Select(row => row.Name));
            while (page.HasMoreRelationshipDisplayRows)
            {
                page.LoadMoreRelationshipsCommand.Execute(null);
                TestDispatcher.Drain();
                RunLayout(window);
                foreach (var row in page.RelationshipDisplayRows.Where(row => row.Name.StartsWith("Ally ", StringComparison.Ordinal)))
                    seenAllies.Add(row.Name);
            }
            Assert.Equal(130, seenAllies.Count);
            window.Width = 640;
            page.SelectTab(EntityTabIds.Overview);
            RunLayout(window);
            pageScroller.Offset = default;
            RunLayout(window);
            if (!string.IsNullOrWhiteSpace(renderFolder))
            {
                Thread.Sleep(400);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                TestDispatcher.Drain();
                RunLayout(window);
                using var narrow = new RenderTargetBitmap(new PixelSize(640, 768));
                narrow.Render(window);
                narrow.Save(Path.Combine(renderFolder, $"local-preview-narrow-{theme}.png"), PngBitmapEncoderOptions.Default);
            }

            window.Close();
        });
    }

    [Fact]
    public void LongBiography_UsesTheFullWidthSourceAwareCardAtDesktopAndCompactSizes()
    {
        var bio = string.Join(" ", Enumerable.Repeat(
            "Spider-Man protects New York while balancing his work, family, and the responsibilities of a hero.", 18));
        using (var context = Context())
        {
            context.EntityFacts.Add(new EntityFact
            {
                Kind = ComicMetadataEntityKind.Character,
                EntityId = _characterId,
                FactKind = EntityFactKind.Description,
                Value = bio,
                SourceKind = EntityFactSourceKind.Provider,
                SourceProvider = ComicProvider.Metron,
            });
            context.SaveChanges();
        }

        var page = Page();
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 1366, Height = 768, Content = view };
            window.Show();
            Load(page);
            RunLayout(window);

            Assert.DoesNotContain(page.ProfileSheet.Additional, row => row.Label == "Bio");
            Assert.Equal(bio, page.ProfileSheet.Biography?.Value);
            Assert.Equal("Metron", page.ProfileSheet.Biography?.SourceLabel);

            var sourceCard = view.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Name == "SourceAwareCard");
            var biographyText = sourceCard.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Text == bio);
            Assert.True(sourceCard.Bounds.Width > 900);
            Assert.InRange(biographyText.Bounds.Width, 450, 720);
            Assert.True(biographyText.Bounds.Height < 700);

            var scroller = view.FindControl<ScrollViewer>("PageScroller")!;
            string? renderFolder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            void Capture(string name, int width)
            {
                if (string.IsNullOrWhiteSpace(renderFolder)) return;
                var screenY = sourceCard.TranslatePoint(new Point(0, 0), view)?.Y ?? 0;
                scroller.Offset = new Vector(0, Math.Max(0, scroller.Offset.Y + screenY - 150));
                RunLayout(window);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                TestDispatcher.Drain();
                Directory.CreateDirectory(renderFolder);
                using var bitmap = new RenderTargetBitmap(new PixelSize(width, 768));
                bitmap.Render(window);
                bitmap.Save(Path.Combine(renderFolder, name), PngBitmapEncoderOptions.Default);
            }
            Capture("entity-long-bio-desktop.png", 1366);

            window.Width = 640;
            RunLayout(window);
            Assert.True(sourceCard.Bounds.Width <= 640);
            Assert.True(biographyText.Bounds.Width <= sourceCard.Bounds.Width);
            Capture("entity-long-bio-compact.png", 640);
            window.Close();
        });
    }

    [Fact]
    public void CharacterWithoutComicVineKey_StillShowsCachedFactsInTheirProviderBlocks()
    {
        using (var context = Context())
            CredentialStore.Delete(context, "ComicVine", CredentialKind.ApiKey);

        var page = Page();
        Load(page);

        Assert.Contains(page.ComicVineStoryFactRows, row => row.Label == "Powers" && row.Value == "Route sense · Night sight");
        Assert.Contains(page.CardRows, row => row.Label == "Powers" && row.Value == "Route sense, Night sight");
        Assert.DoesNotContain(page.VerseDbStoryFactRows, row => row.Label == "Powers");
        Assert.Contains(page.VerseDbStoryFactRows, row => row.Value == "Binding signature");
    }

    [Fact]
    public void TimelineMissingOverflow_RoutesToAndFocusesTheNotOnShelfList()
    {
        var page = Page();
        Load(page);
        EntitySectionNavigationRequestedEventArgs? requested = null;
        page.SectionNavigationRequested += (_, args) => requested = args;

        var missingYear = page.Timeline.Single(year => year.Missing > 0);
        missingYear.MissingCommand!.Execute(null);

        Assert.Equal(EntityTabIds.Missing, requested?.TabId);
        Assert.Equal(EntitySectionIds.Missing, requested?.SectionId);
    }

    [Fact]
    public void MetronTeamFacts_AreTheSingleVisibleAffiliationList()
    {
        using (var context = Context())
        {
            context.ComicMetadataExternalIds.Add(new ComicMetadataExternalId
            {
                EntityKind = ComicMetadataEntityKind.Character,
                EntityId = _characterId,
                Provider = ComicProvider.VerseDB,
                ExternalId = "vdb-character",
            });
            context.EntityFacts.Add(new EntityFact
            {
                Kind = ComicMetadataEntityKind.Character,
                EntityId = _characterId,
                FactKind = EntityFactKind.Team,
                Value = "Metron team",
                Position = 2,
                SourceKind = EntityFactSourceKind.Provider,
                SourceProvider = ComicProvider.Metron,
            });
            context.SaveChanges();
        }

        var page = Page();
        Load(page);
        page.SelectTab(EntityTabIds.Connections);

        Assert.Empty(page.VerseDbRelationSectionsForTab);
        Assert.Contains(page.RelationshipDisplayRows, row => row.Name == "Metron team"
            && row.Role == "Team" && row.SourceLabel == "Metron");
    }

    [Fact]
    public void CreatorSheet_PresentsAllCareerFactsWithSourceAndLanguage()
    {
        var page = Page();
        page.Load(ComicMetadataEntityKind.Creator, _creatorId);
        SeriesStructureUiTests.Pump(page.LoadingTask);
        Assert.Null(page.ErrorMessage);

        var rows = page.CareerFactRows.ToList();

        Assert.Contains(rows, row => row.Label == "Roles" && row.Value == "Writer" && row.SourceLabel == "VerseDB");
        Assert.Contains(rows, row => row.Label == "Gender" && row.Value == "Nonbinary");
        Assert.Contains(rows, row => row.Label == "Born" && row.Value == "1980-03-04");
        Assert.Contains(rows, row => row.Label == "Alias" && row.Value == "R. Vale");
        Assert.Contains(rows, row => row.Label == "Localized names" && row.LanguageLabel == "fr");
        Assert.Contains(rows, row => row.Label == "Original language" && row.LanguageLabel == "en · original locale");
        Assert.Contains(rows, row => row.Label == "Awards" && row.Value == "Ink Award");
        Assert.Contains(rows, row => row.Label == "Links" && row.Value == "https://creator.test");
        Assert.DoesNotContain(rows, row => row.Label == "Description");
        Assert.Contains(page.CardRows, row => row.Label == "Born");
        Assert.Contains(page.CardRows, row => row.Label == "First work");
        Assert.Contains(page.CardRows, row => row.Label == "Roles");
        Assert.DoesNotContain(page.CardRows, row => row.Label is "Gender" or "Awards" or "Aliases" or "Links");
        Assert.Equal("Source-labelled biography", page.Description);
        Assert.Empty(page.LegacyProfileRows);
    }

    [Fact]
    public void CreatorCreatedOverflow_FocusesCreatedCharactersAndFactGroupsWrapAtDesktopAndNarrowWidths()
    {
        var page = Page();
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 1366, Height = 768, Content = view };
            window.Show();
            page.Load(ComicMetadataEntityKind.Creator, _creatorId);
            SeriesStructureUiTests.Pump(page.LoadingTask);
            RunLayout(window);

            var factGroups = view.FindControl<ItemsControl>("FactGroupsControl")!;
            var chips = factGroups.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("factChip") && button.IsVisible).ToList();
            Assert.Contains(chips, button => button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "+1"));
            AssertChipsFit(view, chips);

            var createdMore = page.FactGroups.Single(group => group.Title == "Created").Chips[^1];
            createdMore.Command!.Execute(null);
            TestDispatcher.Drain();
            RunLayout(window);
            TestDispatcher.Drain();
            RunLayout(window);

            Assert.Equal(EntityTabIds.Credits, page.SelectedTabId);
            var target = view.FindControl<Control>(EntitySectionIds.CreatorCreatedCharacters);
            Assert.Same(target, TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement());
            Assert.Contains("routeFocus", target!.Classes);
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<Control>(), control =>
                string.Equals(control.Tag as string, EntitySectionIds.CreatorCreatedCharacters, StringComparison.Ordinal)
                && control != target);

            string? renderFolder = Environment.GetEnvironmentVariable("PB_RENDER_OUT");
            if (!string.IsNullOrWhiteSpace(renderFolder))
            {
                Directory.CreateDirectory(renderFolder);
                using var desktop = new RenderTargetBitmap(new PixelSize(1366, 768));
                desktop.Render(window);
                desktop.Save(Path.Combine(renderFolder, "entity-sheet-creator-credits.png"), PngBitmapEncoderOptions.Default);
            }

            window.Width = 640;
            RunLayout(window);
            AssertChipsFit(view, factGroups.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("factChip") && button.IsVisible).ToList());
            if (!string.IsNullOrWhiteSpace(renderFolder))
            {
                using var narrow = new RenderTargetBitmap(new PixelSize(640, 768));
                narrow.Render(window);
                narrow.Save(Path.Combine(renderFolder, "entity-sheet-creator-narrow.png"), PngBitmapEncoderOptions.Default);
            }
            window.Close();
        });
    }

    private static void AssertChipsFit(MetadataEntityDetailScreenView view, IReadOnlyList<Button> chips)
    {
        var factRow = view.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Classes.Contains("factsRow"));
        Assert.NotEmpty(chips);
        foreach (var chip in chips)
        {
            Point? position = chip.TranslatePoint(new Point(0, 0), factRow);
            Assert.True(chip.IsVisible);
            Assert.True(position is not null);
            Assert.True(position!.Value.X >= 0 && position.Value.Y >= 0);
            Assert.True(position.Value.X + chip.Bounds.Width <= factRow.Bounds.Width);
            Assert.True(position.Value.Y + chip.Bounds.Height <= factRow.Bounds.Height);
        }
    }

    [Fact]
    public void RelatedRows_UseOnlyExactVerseDbLinksForLocalRoutesAndReadStatus()
    {
        int seriesId;
        int issueId;
        using (var context = Context())
        {
            var series = new Series { Name = "Matched series" };
            context.Series.Add(series);
            context.SaveChanges();
            seriesId = series.Id;
            var issue = new Issue { SeriesId = seriesId, Number = "1", PageCount = 10, LastPageRead = 10 };
            context.Issues.Add(issue);
            context.SaveChanges();
            issueId = issue.Id;
            context.ComicMetadataExternalIds.AddRange(
                new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Character, EntityId = _characterId, Provider = ComicProvider.VerseDB, ExternalId = "character-91" },
                new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = issueId, Provider = ComicProvider.VerseDB, ExternalId = "issue-39" });
            context.SaveChanges();
        }

        int? openedIssue = null;
        (ComicMetadataEntityKind Kind, int Id)? openedEntity = null;
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, id => openedIssue = id, Context,
            (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        page.OpenEntity = (kind, id, _) => openedEntity = (kind, id);
        using var readContext = Context();
        var rows = page.BuildRelationRows(readContext, new[]
        {
            new EntityRelatedItem { ExternalId = "character-91", RelatedEntityKind = ComicMetadataEntityKind.Character, Name = "Remote alias of Route Test Character" },
            new EntityRelatedItem { ExternalId = "Route Test Character", RelatedEntityKind = ComicMetadataEntityKind.Character, Name = "Route Test Character" },
            new EntityRelatedItem { ExternalId = "issue-39", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Matched series · #1" },
        });

        var linkedCharacter = rows.Single(row => row.ExternalId == "character-91");
        Assert.Equal("Local profile", linkedCharacter.LocalStatus);
        Assert.NotNull(linkedCharacter.OpenCommand);
        linkedCharacter.OpenCommand!.Execute(null);
        Assert.Equal((ComicMetadataEntityKind.Character, _characterId), openedEntity);

        var nameOnlyCharacter = rows.Single(row => row.ExternalId == "Route Test Character");
        Assert.Null(nameOnlyCharacter.LocalStatus);
        Assert.Null(nameOnlyCharacter.OpenCommand);

        var localIssue = rows.Single(row => row.ExternalId == "issue-39");
        Assert.Equal("In library · Read", localIssue.LocalStatus);
        localIssue.OpenCommand!.Execute(null);
        Assert.Equal(issueId, openedIssue);
    }

    [Fact]
    public void RelatedIssueFallback_UsesOnlyUniqueSeriesAndNumberMatches()
    {
        int uniqueIssueId;
        using (var context = Context())
        {
            var uniqueSeries = new Series { Name = "Fallback Series" };
            var ambiguousSeriesA = new Series { Name = "Ambiguous Series" };
            var ambiguousSeriesB = new Series { Name = "Ambiguous Series" };
            context.Series.AddRange(uniqueSeries, ambiguousSeriesA, ambiguousSeriesB);
            context.SaveChanges();
            var uniqueIssue = new Issue { SeriesId = uniqueSeries.Id, Number = "7", PageCount = 20, LastPageRead = 0 };
            context.Issues.AddRange(uniqueIssue,
                new Issue { SeriesId = ambiguousSeriesA.Id, Number = "1", PageCount = 20, LastPageRead = 0 },
                new Issue { SeriesId = ambiguousSeriesB.Id, Number = "1", PageCount = 20, LastPageRead = 0 });
            context.SaveChanges();
            uniqueIssueId = uniqueIssue.Id;
        }

        int? openedIssue = null;
        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, id => openedIssue = id, Context,
            (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        using var readContext = Context();
        var rows = page.BuildRelationRows(readContext, new[]
        {
            new EntityRelatedItem { ExternalId = "remote-unique-issue", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Fallback Series · #7" },
            new EntityRelatedItem { ExternalId = "remote-ambiguous-issue", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Ambiguous Series · #1" },
        });

        var unique = rows.Single(row => row.ExternalId == "remote-unique-issue");
        Assert.Equal("In library · Unread", unique.LocalStatus);
        unique.OpenCommand!.Execute(null);
        Assert.Equal(uniqueIssueId, openedIssue);

        var ambiguous = rows.Single(row => row.ExternalId == "remote-ambiguous-issue");
        Assert.Null(ambiguous.LocalStatus);
        Assert.Null(ambiguous.OpenCommand);
    }

    [Fact]
    public void RelatedIssueFallback_LeavesDuplicateSeriesNamesUnmatchedEvenWhenOnlyOneHasTheIssueNumber()
    {
        using (var context = Context())
        {
            var matchingSeries = new Series { Name = "Duplicate Fallback Series" };
            var otherSeries = new Series { Name = "Duplicate Fallback Series" };
            context.Series.AddRange(matchingSeries, otherSeries);
            context.SaveChanges();
            context.Issues.AddRange(
                new Issue { SeriesId = matchingSeries.Id, Number = "7", PageCount = 20, LastPageRead = 0 },
                new Issue { SeriesId = otherSeries.Id, Number = "8", PageCount = 20, LastPageRead = 0 });
            context.SaveChanges();
        }

        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context,
            (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        using var readContext = Context();
        var rows = page.BuildRelationRows(readContext, new[]
        {
            new EntityRelatedItem { ExternalId = "remote-duplicate-series-issue", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Duplicate Fallback Series · #7" },
        });

        var unmatched = Assert.Single(rows);
        Assert.Null(unmatched.LocalStatus);
        Assert.Null(unmatched.OpenCommand);
    }

    [Fact]
    public void RelatedIssueLinks_KeepPlaceholderAndMissingFilesOutOfLibraryStatusAndLocalOpen()
    {
        int placeholderIssueId;
        int missingFileIssueId;
        using (var context = Context())
        {
            var series = new Series { Name = "Unavailable issues" };
            context.Series.Add(series);
            context.SaveChanges();
            var placeholder = new Issue { SeriesId = series.Id, Number = "1", PageCount = 20, LastPageRead = 0, IsPlaceholder = true };
            var missingFile = new Issue { SeriesId = series.Id, Number = "2", PageCount = 20, LastPageRead = 0, FileIsMissing = true };
            context.Issues.AddRange(placeholder, missingFile);
            context.SaveChanges();
            placeholderIssueId = placeholder.Id;
            missingFileIssueId = missingFile.Id;
            context.ComicMetadataExternalIds.AddRange(
                new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = placeholderIssueId, Provider = ComicProvider.VerseDB, ExternalId = "remote-placeholder-issue" },
                new ComicMetadataExternalId { EntityKind = ComicMetadataEntityKind.Issue, EntityId = missingFileIssueId, Provider = ComicProvider.VerseDB, ExternalId = "remote-missing-file-issue" });
            context.SaveChanges();
        }

        var page = new MetadataEntityDetailScreenViewModel(() => { }, _ => { }, _ => { }, Context,
            (_, _, _) => Task.FromResult(EntityProfileOutcome.NotDue));
        using var readContext = Context();
        var rows = page.BuildRelationRows(readContext, new[]
        {
            new EntityRelatedItem { ExternalId = "remote-placeholder-issue", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Unavailable issues · #1" },
            new EntityRelatedItem { ExternalId = "remote-missing-file-issue", RelatedEntityKind = ComicMetadataEntityKind.Issue, Name = "Unavailable issues · #2" },
        });

        var placeholderRow = rows.Single(row => row.ExternalId == "remote-placeholder-issue");
        Assert.Null(placeholderRow.LocalStatus);
        Assert.Null(placeholderRow.OpenCommand);
        var missingFileRow = rows.Single(row => row.ExternalId == "remote-missing-file-issue");
        Assert.Null(missingFileRow.LocalStatus);
        Assert.Null(missingFileRow.OpenCommand);
    }

    [Fact]
    public void SectionRoute_SelectsTabThenScrollsAndFocusesItsNamedSection()
    {
        var page = Page();
        Theming.FoundationStyleTests.WithFoundation("default", () =>
        {
            var view = new MetadataEntityDetailScreenView { DataContext = page };
            var window = new Window { Width = 960, Height = 560, Content = view };
            window.Show();
            Load(page);
            RunLayout(window);

            Assert.True(page.RequestSectionNavigation(EntityTabIds.Connections, EntitySectionIds.ConnectionsFacts));
            TestDispatcher.Drain();
            RunLayout(window);
            TestDispatcher.Drain();
            RunLayout(window);

            var target = view.FindControl<Control>(EntitySectionIds.ConnectionsFacts);
            Assert.Equal(EntityTabIds.Connections, page.SelectedTabId);
            Assert.Same(target, TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement());
            Assert.True(view.FindControl<ScrollViewer>("PageScroller")!.Offset.Y > 0);
            Assert.Contains("routeFocus", target!.Classes);
            window.Close();
        });
    }
}
