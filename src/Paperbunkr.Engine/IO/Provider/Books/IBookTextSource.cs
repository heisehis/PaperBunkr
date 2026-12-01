#nullable enable annotations
using System;
using System.Collections.Generic;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public interface IBookTextSource : IDisposable
	{
		BookMetadata Metadata { get; }

		IReadOnlyList<BookChapter> Chapters { get; }

		IReadOnlyList<BookPrintPage> PrintPages => Array.Empty<BookPrintPage>();
	}

	public sealed record BookPrintPage(string Label, int ChapterIndex, string? Fragment);

	public sealed class BookMetadata
	{
		public string Title { get; init; } = string.Empty;

		public string? Author { get; init; }

		public string? SeriesName { get; init; }

		public string? Subtitle { get; init; }

		public string? Publisher { get; init; }

		public string? LanguageISO { get; init; }

		public string? ISBN { get; init; }

		public float? SeriesIndex { get; init; }

		public string? Description { get; init; }

		public float? Rating { get; init; }

		public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();

		public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

		public byte[]? CoverImageBytes { get; init; }
	}

	public sealed class BookChapter
	{
		public string Title { get; set; } = string.Empty;

		public IReadOnlyList<BookParagraph> Paragraphs { get; set; } = Array.Empty<BookParagraph>();

		public string? Html { get; set; }

		public string? PartTitle { get; set; }

		public IReadOnlyList<BookSection> Sections { get; set; } = Array.Empty<BookSection>();
	}

	public sealed class BookSection
	{
		public string Title { get; init; } = string.Empty;

		public string? Fragment { get; init; }

		public string? PartTitle { get; init; }
	}

	public sealed class BookParagraph
	{
		public string Text { get; set; } = string.Empty;

		public IReadOnlyList<BookTextSpan> Spans { get; set; } = Array.Empty<BookTextSpan>();
	}

	public readonly record struct BookTextSpan(int Start, int Length, bool Bold, bool Italic);
}
