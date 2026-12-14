using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Paperbunkr.App.Controls;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;

namespace Paperbunkr.ScrollHarness;

internal static class RecycleCostProbe
{
    private sealed record Variant(string Name, Func<Control, bool> Remove, Action<Control>? Pre = null, Func<Control>? Template = null, double Nudge = 0);

    public static void Run(Func<LibraryScreenViewModel> makeVm)
    {
        static bool IsRibbon(Control c) => c is Border { Child: TextBlock } b && b.Classes.Count == 0 && !b.IsHitTestVisible && b.GetLogicalParent() is Grid;
        static bool IsTitleBlock(Control c) => c is StackPanel sp && Grid.GetRow(sp) == 1 && sp.GetLogicalParent() is Grid;
        static bool IsScrim(Control c) => c is Border b && b.Classes.Contains("libScrim");
        static bool IsCover(Control c) => c is Image i && AsyncCoverImage.GetSourceId(i) is not null;

        var variants = new[]
        {
            new Variant("full card (baseline)", _ => false),
            new Variant("1 px nudge, nothing realized", _ => false, Nudge: 1),
            new Variant("template = plain Border", _ => false, Template: () => new Border { Background = Avalonia.Media.Brushes.Gray }),
            new Variant("template = empty Button.card", _ => false, Template: () => new Button { Classes = { "card" } }),
            new Variant("template = Button.card + Grid + 2 Borders", _ => false, Template: () => new Button
            {
                Classes = { "card" },
                Content = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Children = { new Border { Classes = { "cover", "posterCover" }, Height = 200 }, new TextBlock { Text = "x", [Grid.RowProperty] = 1 } } },
            }),
            new Variant("- TileCosmeticsOverlay", c => c is TileCosmeticsOverlay),
            new Variant("- PlaceholderCoverText", c => c is PlaceholderCoverText),
            new Variant("- all LazyParts (5 + captions)", c => c is LazyPart),
            new Variant("- edition ribbon", IsRibbon),
            new Variant("- title block", IsTitleBlock),
            new Variant("- libScrim", IsScrim),
            new Variant("- cover Image", IsCover),
            new Variant("~ no SharedElement key", _ => false, card =>
            {
                foreach (var border in card.GetLogicalDescendants().OfType<Border>().Where(b => b.Name == "PosterIssueCoverBorder"))
                {
                    border.ClearValue(SharedElement.KeyProperty);
                    border.ClearValue(SharedElement.ImageSourceProperty);
                }
            }),
            new Variant("~ fixed sizes (no $parent size bindings)", _ => false, card =>
            {
                foreach (var button in card.GetLogicalDescendants().OfType<Button>().Take(1))
                {
                    double w = button.Bounds.Width;
                    button.ClearValue(Avalonia.Layout.Layoutable.WidthProperty);
                    button.Width = w;
                }

                foreach (var border in card.GetLogicalDescendants().OfType<Border>().Where(b => b.Name == "PosterIssueCoverBorder"))
                {
                    double h = border.Bounds.Height;
                    border.ClearValue(Avalonia.Layout.Layoutable.HeightProperty);
                    border.Height = h;
                }
            }),
            new Variant("- everything but cover + title", c => c is TileCosmeticsOverlay or PlaceholderCoverText or LazyPart || IsRibbon(c) || IsScrim(c)),
        };

        if (Environment.GetEnvironmentVariable("PB_ONLY_BASELINE") is not null)
        {
            variants = variants.Take(1).ToArray();
        }

        Console.WriteLine("Recycle cost: jump the poster grid by one viewport (every realized card rebinds to a new row), median of 16 jumps.");
        Console.WriteLine($"{"variant",-44} {"layout ms",10} {"jobs ms",8} {"total ms",9} {"cards",6} {"ms/card",8}");
        foreach (var variant in variants)
        {
            var vm = makeVm();
            var view = new LibraryScreen { DataContext = vm };
            var window = new Window { Width = 1600, Height = 1000, Content = view };
            window.Show();
            Settle();
            var scroll = view.FindControl<ScrollViewer>("PosterGridScrollViewer") ?? throw new InvalidOperationException("no grid");
            if (variant.Template is { } build)
            {
                var items = scroll.GetVisualDescendants().OfType<VirtualizingWrapPanel>().First().GetVisualAncestors().OfType<ItemsControl>().First();
                items.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((_, _) => build());
                Settle();
            }

            double step = scroll.Viewport.Height + 40;

            for (int i = 0; i < 20; i++)
            {
                scroll.Offset = new Vector(0, i * step);
                Settle();
            }

            scroll.Offset = new Vector(0, 0);
            Settle();

            var panel = scroll.GetVisualDescendants().OfType<VirtualizingWrapPanel>().First();
            foreach (var container in panel.Children.ToList())
            {
                Prune(container, variant.Remove);
                variant.Pre?.Invoke(container);
            }

            Settle();
            var buttonsBefore = new HashSet<Button>(panel.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("card")), ReferenceEqualityComparer.Instance);
            var marksBefore = new HashSet<BrandMark>(panel.GetVisualDescendants().OfType<BrandMark>(), ReferenceEqualityComparer.Instance);
            var layouts = new List<double>();
            var jobs = new List<double>();
            int cards = 0;
            for (int i = 1; i <= 16; i++)
            {
                scroll.Offset = new Vector(0, variant.Nudge > 0 ? step + (i * variant.Nudge) : i * step);
                long t0 = Stopwatch.GetTimestamp();
                window.UpdateLayout();
                layouts.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
                long t1 = Stopwatch.GetTimestamp();
                Dispatcher.UIThread.RunJobs();
                jobs.Add(Stopwatch.GetElapsedTime(t1).TotalMilliseconds);
                cards = panel.Children.Count(c => c.IsVisible);
                Settle();
            }

            var itemsHost = panel.GetVisualAncestors().OfType<ItemsControl>().First();
            int checkedCards = 0, wrong = 0;
            foreach (var container in panel.Children.Where(c => c.IsVisible))
            {
                int idx = itemsHost.IndexFromContainer(container);
                var expected = idx >= 0 ? itemsHost.Items[idx] as Paperbunkr.App.Models.IssueListRow : null;
                var card = container.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("card"));
                var title = card?.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => t.IsVisible && t.Text is { Length: > 0 } && !t.Text.StartsWith('#') && t.FindAncestorOfType<BrandMark>() is null);
                var cover = card?.GetVisualDescendants().OfType<Image>().FirstOrDefault(i => AsyncCoverImage.GetSourceId(i) is not null);
                var mark = card?.GetVisualDescendants().OfType<BrandMark>().FirstOrDefault();
                checkedCards++;
                if (checkedCards <= 3)
                {
                    var cp = container as Avalonia.Controls.Presenters.ContentPresenter;
                    Console.WriteLine($"    card {checkedCards}: idx {idx}, expected {expected?.Id}/{expected?.SeriesName}/{expected?.CoverKey}/{expected?.Publisher}; presenter content {(cp?.Content as Paperbunkr.App.Models.IssueListRow)?.Id}; card ctx {(card?.DataContext as Paperbunkr.App.Models.IssueListRow)?.Id}; title '{title?.Text}'; cover {(cover is null ? "-" : AsyncCoverImage.GetSourceId(cover))}; mark {mark?.Value}");
                }

                if (expected is null || !ReferenceEquals(card?.DataContext, expected) || title?.Text != expected.SeriesName
                    || (cover is not null && AsyncCoverImage.GetSourceId(cover) != expected.CoverKey) || (mark is not null && mark.Value != expected.Publisher))
                {
                    wrong++;
                }
            }

            Console.WriteLine($"    correctness: {checkedCards} visible cards checked, {wrong} showing the wrong row");
            var buttonsAfter = panel.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("card")).ToList();
            var marksAfter = panel.GetVisualDescendants().OfType<BrandMark>().ToList();
            Console.WriteLine($"    identity: cards before {buttonsBefore.Count}, after {buttonsAfter.Count}, survived {buttonsAfter.Count(buttonsBefore.Contains)}; BrandMarks before {marksBefore.Count}, after {marksAfter.Count}, survived {marksAfter.Count(marksBefore.Contains)}");
            double layout = Median(layouts);
            double job = Median(jobs);
            Console.WriteLine($"{variant.Name,-44} {layout,10:F1} {job,8:F1} {layout + job,9:F1} {cards,6} {(layout + job) / Math.Max(1, cards),8:F2}");
            window.Close();
            Settle();
        }
    }

    public static void Breakdown(Func<LibraryScreenViewModel> makeVm)
    {
        var vm = makeVm();
        var view = new LibraryScreen { DataContext = vm };
        var window = new Window { Width = 1600, Height = 1000, Content = view };
        window.Show();
        Settle();
        var scroll = view.FindControl<ScrollViewer>("PosterGridScrollViewer") ?? throw new InvalidOperationException("no grid");
        var panel = scroll.GetVisualDescendants().OfType<VirtualizingWrapPanel>().First();
        var items = panel.GetVisualAncestors().OfType<ItemsControl>().First();
        var rows = vm.IssueList.FlatRows.ToList();
        var totals = new Dictionary<string, double>();
        void Add(string key, double ms) => totals[key] = totals.GetValueOrDefault(key) + ms;

        int cards = 0;
        for (int round = 0; round < 6; round++)
        {
            var containers = panel.Children.Where(c => c.IsVisible).ToList();
            foreach (var container in containers)
            {
                int index = 300 + (round * 97) + cards % 61;
                var row = rows[index % rows.Count];
                long t0 = Stopwatch.GetTimestamp();
                items.ItemContainerGenerator.PrepareItemContainer(container, row, index);
                Add("(bind: PrepareItemContainer)", Stopwatch.GetElapsedTime(t0).TotalMilliseconds);

                foreach (var visual in PostOrder(container))
                {
                    if (visual is not Control l || l.IsMeasureValid || Avalonia.Layout.LayoutInformation.GetPreviousMeasureConstraint(l) is not { } size)
                    {
                        continue;
                    }

                    long tm = Stopwatch.GetTimestamp();
                    l.Measure(size);
                    Add($"measure {Key(l)}", Stopwatch.GetElapsedTime(tm).TotalMilliseconds);
                }

                long ta = Stopwatch.GetTimestamp();
                container.Arrange(container.Bounds);
                Add("(arrange card)", Stopwatch.GetElapsedTime(ta).TotalMilliseconds);
                cards++;
            }

            long tj = Stopwatch.GetTimestamp();
            Dispatcher.UIThread.RunJobs();
            Add("(dispatcher jobs after)", Stopwatch.GetElapsedTime(tj).TotalMilliseconds);
            long tl = Stopwatch.GetTimestamp();
            window.UpdateLayout();
            Add("(window layout after)", Stopwatch.GetElapsedTime(tl).TotalMilliseconds);
            Settle();
        }

        Console.WriteLine($"Breakdown over {cards} card rebinds (ms per card, exclusive measure time per element):");
        foreach (var (key, ms) in totals.OrderByDescending(kv => kv.Value).Take(28))
        {
            Console.WriteLine($"  {key,-70} {ms / cards,7:F3}");
        }

        Console.WriteLine($"  {"TOTAL",-70} {totals.Values.Sum() / cards,7:F3}");
        window.Close();
    }

    private static IEnumerable<Visual> PostOrder(Visual root)
    {
        foreach (var child in root.GetVisualChildren())
        {
            foreach (var v in PostOrder(child))
            {
                yield return v;
            }
        }

        yield return root;
    }

    private static string Key(Control c)
    {
        string name = c.Name is { Length: > 0 } n ? "#" + n : c.Classes.Count > 0 ? "." + string.Join(".", c.Classes.Where(x => !x.StartsWith(':'))) : "";
        string parent = c.Parent is Control p ? p.GetType().Name : c.TemplatedParent?.GetType().Name ?? "";
        return $"{c.GetType().Name}{name} (in {parent})";
    }

    public static void BrandMarkCost()
    {
        var names = new[] { "Marvel", "Image", "DC Comics", "Dark Horse Comics", "IDW Publishing", "Boom! Studios", "Viz Media", "Dynamite Entertainment" };
        for (int i = 0; i < 200; i++)
        {
            Paperbunkr.App.Services.MarkResolver.Instance.ResolvePublisher(names[i % names.Length], 1990 + (i % 30), 1 + (i % 12));
        }

        long t0 = Stopwatch.GetTimestamp();
        for (int i = 0; i < 3000; i++)
        {
            Paperbunkr.App.Services.MarkResolver.Instance.ResolvePublisher(names[i % names.Length], 1990 + (i % 30), 1 + (i % 12));
        }

        Console.WriteLine($"MarkResolver.ResolvePublisher: {Stopwatch.GetElapsedTime(t0).TotalMilliseconds / 3000:F3} ms per call");

        var host = new WrapPanel { Width = 1500 };
        var marks = new List<BrandMark>();
        for (int i = 0; i < 56; i++)
        {
            var mark = new BrandMark { Family = MarkFamily.Publisher, ShowText = false, Classes = { "coverLogo" } };
            marks.Add(mark);
            host.Children.Add(new Border { Width = 160, Height = 240, Child = mark });
        }

        var window = new Window { Width = 1600, Height = 1000, Content = new ScrollViewer { Content = host } };
        window.Show();
        Settle();

        foreach (bool allThree in new[] { true, false, true, false })
        {
            var times = new List<double>();
            for (int round = 0; round < 20; round++)
            {
                long tr = Stopwatch.GetTimestamp();
                for (int i = 0; i < marks.Count; i++)
                {
                    int k = (round * 7) + i;
                    marks[i].Value = names[k % names.Length];
                    if (allThree)
                    {
                        marks[i].Year = 1990 + (k % 30);
                        marks[i].Month = 1 + (k % 12);
                    }
                }

                window.UpdateLayout();
                times.Add(Stopwatch.GetElapsedTime(tr).TotalMilliseconds);
                Settle();
            }

            Console.WriteLine($"BrandMark rebind ({(allThree ? "Value+Year+Month" : "Value only")}) + layout: {Median(times) / marks.Count:F3} ms per mark");
        }

        window.Close();
    }

    private static double Median(List<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[sorted.Count / 2];
    }

    private static void Settle()
    {
        for (int i = 0; i < 6; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(20);
        }
    }

    private static void Prune(Control root, Func<Control, bool> remove)
    {
        var matches = root.GetLogicalDescendants().OfType<Control>().Where(remove).ToList();
        foreach (var match in matches)
        {
            switch (match.GetLogicalParent())
            {
                case Panel panel:
                    panel.Children.Remove(match);
                    break;
                case Decorator decorator when ReferenceEquals(decorator.Child, match):
                    decorator.Child = null;
                    break;
                case ContentControl content when ReferenceEquals(content.Content, match):
                    content.Content = null;
                    break;
            }
        }
    }
}
