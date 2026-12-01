namespace Paperbunkr.Mobile.Core.Source;

public interface IComicSource
{
    string DisplayName { get; }

    long? Size { get; }

    DateTimeOffset? LastModified { get; }

    Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default);
}

public sealed class ComicSourceAccessException : Exception
{
    public ComicSourceAccessException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
