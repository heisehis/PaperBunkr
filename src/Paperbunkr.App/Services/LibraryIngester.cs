using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Daemon.Import;

namespace Paperbunkr.App.Services;

public sealed class LibraryIngester : ILibraryIngester
{
    private readonly LibraryFolderScanner _scanner;

    public LibraryIngester(LibraryFolderScanner? scanner = null) => _scanner = scanner ?? new LibraryFolderScanner();

    public async Task<int?> IngestAsync(string filePath, CancellationToken cancellationToken)
    {
        var result = await _scanner.ImportNewFilesAsync(new[] { filePath }, new Progress<(int Done, int Total)>(), cancellationToken).ConfigureAwait(false);
        if (result.AddedIssueIds.Count > 0)
        {
            return result.AddedIssueIds[0];
        }

        using var context = PaperbunkrDb.CreateContext();
        return context.Issues.Where(i => i.FilePath == filePath).Select(i => (int?)i.Id).FirstOrDefault();
    }
}
