using Paperbunkr.Mobile.Core.Archive;
using Paperbunkr.Mobile.Core.Source;

namespace Paperbunkr.Mobile.Core.Tests.Archive;

/// <summary>The non-seekable temp-copy path. Class name contains "Archive" so the Step 2 filter picks it up.</summary>
public class ArchiveSeekableStreamTests
{
    [Fact]
    public async Task Seekable_stream_is_used_directly_without_a_copy()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "1.jpg");
        var tmp = dir.File("tmp");
        await using var lease = await SeekableStreamAdapter.EnsureSeekableAsync(File.OpenRead(path), tmp, null);
        Assert.Null(lease.TempPath);
        Assert.False(Directory.Exists(tmp) && Directory.EnumerateFiles(tmp).Any());
    }

    [Fact]
    public async Task Non_seekable_stream_is_copied_read_and_the_copy_removed()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "2.jpg", "1.jpg");
        using var guard = new SourceGuard(path);
        var tmp = dir.File("tmp");
        var source = new NonSeekableStream(File.OpenRead(path));

        string? tempPath;
        await using (var lease = await SeekableStreamAdapter.EnsureSeekableAsync(source, tmp, new FileInfo(path).Length))
        {
            tempPath = lease.TempPath;
            Assert.NotNull(tempPath);
            Assert.StartsWith(tmp, tempPath);
            Assert.True(source.Disposed);
            using var archive = CbzArchive.Open(lease.Stream, leaveOpen: true);
            Assert.Equal(Fixtures.PageBytes("1.jpg"), archive.ReadPage(0));
        }
        Assert.False(File.Exists(tempPath));
        Assert.Empty(Directory.EnumerateFiles(tmp));
    }

    [Fact]
    public async Task Copy_is_removed_when_the_provider_fails_mid_stream()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), Enumerable.Range(1, 30).Select(i => ($"{i}.jpg", Fixtures.RandomBytes(5000, i))));
        var tmp = dir.File("tmp");
        long half = new FileInfo(path).Length / 2;
        var source = new NonSeekableStream(File.OpenRead(path), failAfter: half);

        await Assert.ThrowsAsync<IOException>(() => SeekableStreamAdapter.EnsureSeekableAsync(source, tmp, null));
        Assert.True(source.Disposed);
        Assert.Empty(Directory.EnumerateFiles(tmp));
    }

    [Fact]
    public async Task Copy_is_removed_when_the_copied_file_is_not_an_archive()
    {
        using var dir = new TempDir();
        var path = dir.File("photo.cbz");
        File.WriteAllBytes(path, Fixtures.PageBytes("photo", 4000));
        var tmp = dir.File("tmp");

        await using (var lease = await SeekableStreamAdapter.EnsureSeekableAsync(new NonSeekableStream(File.OpenRead(path)), tmp, null))
        {
            Assert.Equal(ArchiveError.NotAnArchive, Assert.Throws<ArchiveException>(() => CbzArchive.Open(lease.Stream, leaveOpen: true)).Error);
        }
        Assert.Empty(Directory.EnumerateFiles(tmp));
    }

    [Fact]
    public async Task Not_enough_free_space_fails_before_copying()
    {
        using var dir = new TempDir();
        var path = Fixtures.CreateCbz(dir.File("a.cbz"), "1.jpg");
        var tmp = dir.File("tmp");
        var source = new NonSeekableStream(File.OpenRead(path));

        var ex = await Assert.ThrowsAsync<ArchiveException>(() => SeekableStreamAdapter.EnsureSeekableAsync(source, tmp, 10_000_000, _ => 1_000_000));
        Assert.Equal(ArchiveError.NotEnoughSpace, ex.Error);
        Assert.True(source.Disposed);
        Assert.Empty(Directory.EnumerateFiles(tmp));
    }

    [Fact]
    public void Startup_sweep_removes_leftover_copies()
    {
        using var dir = new TempDir();
        var tmp = dir.File("tmp");
        Directory.CreateDirectory(tmp);
        File.WriteAllText(Path.Combine(tmp, "a.cbz"), "x");
        File.WriteAllText(Path.Combine(tmp, "b.cbz"), "x");

        Assert.Equal(2, SeekableStreamAdapter.SweepTempDirectory(tmp));
        Assert.Empty(Directory.EnumerateFiles(tmp));
        Assert.Equal(0, SeekableStreamAdapter.SweepTempDirectory(dir.File("missing")));
    }
}
