using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Skia;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
[assembly: TestCollectionOrderer(
    "Paperbunkr.App.Tests.AvaloniaFirstCollectionOrderer", "Paperbunkr.App.Tests")]

namespace Paperbunkr.App.Tests;

public class AvaloniaFirstCollectionOrderer : ITestCollectionOrderer
{
    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections) =>
        testCollections.OrderByDescending(c => c.DisplayName == nameof(AvaloniaTestCollection));
}

public static class TestAppBuilder
{
    private static bool _initialized;
    private static readonly object InitLock = new();

    public static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (InitLock)
        {
            if (_initialized)
            {
                return;
            }

            PinnedThread.Run(() =>
            {
                AppBuilder.Configure<Application>()
                    .UseSkia()
                    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                    .SetupWithoutStarting();
                return true;
            });
            _initialized = true;
        }
    }
}

[CollectionDefinition(nameof(AvaloniaTestCollection))]
public class AvaloniaTestCollection : ICollectionFixture<AvaloniaTestCollection>
{
    public AvaloniaTestCollection()
    {
        TestAppBuilder.EnsureInitialized();

        string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"paperbunkr_covers_global_{System.Guid.NewGuid():N}");
        Paperbunkr.App.Services.CoverThumbnailPaths.ThumbnailDirectory = System.IO.Path.Combine(root, "thumbnails");
        Paperbunkr.App.Services.BookCoverThumbnailPaths.ThumbnailDirectory = System.IO.Path.Combine(root, "book-thumbnails");
        Paperbunkr.App.Services.Covers.CustomCoverPaths.Directory = System.IO.Path.Combine(root, "custom-covers");
        Paperbunkr.App.Services.Covers.CustomBookCoverPaths.Directory = System.IO.Path.Combine(root, "custom-book-covers");
        Paperbunkr.App.Services.Covers.CoverCacheState.FilePath = System.IO.Path.Combine(root, "cover-cache-state.json");
    }
}
