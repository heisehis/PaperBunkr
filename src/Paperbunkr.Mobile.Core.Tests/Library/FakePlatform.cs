using Paperbunkr.Mobile.Core.Library;
using Paperbunkr.Mobile.Core.Source;
using Paperbunkr.Mobile.Core.Tests.Archive;

namespace Paperbunkr.Mobile.Core.Tests.Library;

/// <summary>A picked file: a temp-dir file reached by a fake <c>content://</c> URI, optionally served non-seekable.</summary>
public sealed class FakeSource : IComicSource
{
    public FakeSource(string path, string uri, bool seekable = true)
    {
        Path = path;
        Uri = uri;
        Seekable = seekable;
    }

    public string Path { get; }

    public string Uri { get; }

    public bool Seekable { get; }

    public string DisplayName { get; set; } = "";

    public long? Size => File.Exists(Path) ? new FileInfo(Path).Length : null;

    public DateTimeOffset? LastModified => File.Exists(Path) ? File.GetLastWriteTimeUtc(Path) : null;

    public bool Revoked { get; set; }

    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default)
    {
        if (Revoked)
            throw new ComicSourceAccessException("Permission to this file was revoked.");
        if (!File.Exists(Path))
            throw new ComicSourceAccessException("The file is no longer there.");
        Stream s = File.Open(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(Seekable ? s : new NonSeekableStream(s));
    }
}

/// <summary>Fake persisted grants: tracks what was taken and released, and can refuse (the Android grant cap).</summary>
public sealed class FakeGrants : IAccessGrants
{
    private readonly Dictionary<string, FakeSource> held = new(StringComparer.Ordinal);

    public List<string> Taken { get; } = new();

    public List<string> Released { get; } = new();

    public bool RefuseTake { get; set; }

    public IReadOnlyCollection<string> Held => held.Keys;

    /// <summary>What the document picker returns for a file. The same path always gets the same URI.</summary>
    public FakeSource Pick(string path, bool seekable = true) =>
        new(path, "content://fake.provider/document/" + System.IO.Path.GetFileName(path), seekable) { DisplayName = System.IO.Path.GetFileName(path) };

    public Task<string> TakeAsync(IComicSource picked, CancellationToken cancellationToken = default)
    {
        if (RefuseTake)
            throw new AccessGrantException("Couldn't keep access to this file (too many files held).");
        var source = (FakeSource)picked;
        held[source.Uri] = source;
        Taken.Add(source.Uri);
        return Task.FromResult(source.Uri);
    }

    public Task<IComicSource> ResolveAsync(string reference, CancellationToken cancellationToken = default)
    {
        if (!held.TryGetValue(reference, out var source))
            throw new ComicSourceAccessException("The saved access to this file no longer resolves.");
        return Task.FromResult<IComicSource>(source);
    }

    public Task ReleaseAsync(string reference, CancellationToken cancellationToken = default)
    {
        held.Remove(reference);
        Released.Add(reference);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> ListHeldAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<string>>(held.Keys.ToList());

    /// <summary>Simulates the platform dropping a grant (e.g. the provider's data was cleared).</summary>
    public void Revoke(string reference) => held.Remove(reference);
}
