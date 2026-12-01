using System;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Books;

public static class BookTextSourceFactory
{
    public static IBookTextSource Create(BookFormat format, string filePath) => format switch
    {
        BookFormat.Epub => new EpubBookSource(filePath),
        BookFormat.Fb2 => new Fb2BookSource(filePath),
        BookFormat.Mobi => new MobiBookSource(filePath),
        BookFormat.Pdf => new PdfBookSource(filePath),
        _ => throw new NotSupportedException($"No IBookTextSource implementation is registered for {format}."),
    };
}
