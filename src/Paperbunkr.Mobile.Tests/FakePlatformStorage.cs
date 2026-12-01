using System.IO.Compression;
using Paperbunkr.Mobile.Core.Data;
using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Source;
using Paperbunkr.Mobile.Services;

namespace Paperbunkr.Mobile.Tests;

/// <summary>A fake device: files in a temp folder, a picker that returns whatever the test queues, grants tracked.</summary>
internal sealed class FakePlatformStorage : IPlatformStorage, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pb-mobile-shell-tests", Guid.NewGuid().ToString("N"));
    private readonly HashSet<string> held = new();

    public FakePlatformStorage()
    {
        Directory.CreateDirectory(Downloads);
        Paths = new LibraryPaths(Path.Combine(root, "files"), Path.Combine(root, "cache"));
    }

    public string Downloads => Path.Combine(root, "Download");

    public LibraryPaths Paths { get; }

    public Queue<string?> NextPicks { get; } = new();

    public List<string> Released { get; } = new();

    /// <summary>A CBZ of random "pages" (not decodable images; the tests' fake encoder doesn't care).</summary>
    public string MakeComic(string name, int pages, int seed)
    {
        string path = Path.Combine(Downloads, name);
        using var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
        var rng = new Random(seed);
        for (int i = 1; i <= pages; i++)
        {
            var bytes = new byte[1500];
            rng.NextBytes(bytes);
            using var s = zip.CreateEntry($"{i:000}.jpg").Open();
            s.Write(bytes);
        }
        return path;
    }

    public Task<IComicSource?> PickComicAsync(CancellationToken cancellationToken = default)
    {
        string? path = NextPicks.Dequeue();
        return Task.FromResult<IComicSource?>(path is null ? null : new Source(path));
    }

    public Task<string> TakeAsync(IComicSource picked, CancellationToken cancellationToken = default)
    {
        string reference = "content://fake/" + Path.GetFileName(((Source)picked).Path);
        held.Add(reference);
        return Task.FromResult(reference);
    }

    public Task<IComicSource> ResolveAsync(string reference, CancellationToken cancellationToken = default)
    {
        if (!held.Contains(reference))
            throw new ComicSourceAccessException("No longer allowed.");
        return Task.FromResult<IComicSource>(new Source(Path.Combine(Downloads, reference["content://fake/".Length..])));
    }

    public Task ReleaseAsync(string reference, CancellationToken cancellationToken = default)
    {
        held.Remove(reference);
        Released.Add(reference);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> ListHeldAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<string>>(held.ToList());

    /// <summary>Simulates a grant taken and never recorded (the process died before the catalog was saved).</summary>
    public void LeakGrant(string reference) => held.Add(reference);

    private readonly List<Database> databases = new();

    /// <summary>A library over a fresh SQLite database in this fake device's files folder (closed on dispose). Calling it again
    /// opens the same file: what a process restart looks like.</summary>
    public LibraryService OpenLibrary(TimeProvider? clock = null)
    {
        var database = Database.Open(Paths.DatabasePath);
        databases.Add(database);
        return new LibraryService(database, this, Paths, clock);
    }

    public void Dispose()
    {
        foreach (var database in databases)
            database.Dispose();
        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class Source(string path) : IComicSource
    {
        public string Path { get; } = path;

        public string DisplayName => System.IO.Path.GetFileName(Path);

        public long? Size => File.Exists(Path) ? new FileInfo(Path).Length : null;

        public DateTimeOffset? LastModified => null;

        public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(Path))
                throw new ComicSourceAccessException("The file is gone.");
            return Task.FromResult<Stream>(File.OpenRead(Path));
        }
    }
}
