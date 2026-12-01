#nullable enable annotations
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using cYo.Projects.ComicRack.Engine.IO.Provider.Books.Mobi;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public sealed class MobiBookSource : IBookTextSource
	{
		private static readonly Regex s_pagebreakMarker = new Regex(@"<mbp:pagebreak\s*/?>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex s_headingSplit = new Regex(@"(?=<h[1-3][^>]*>)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex s_headingText = new Regex(@"<h[1-3][^>]*>(.*?)</h[1-3]>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
		private static readonly Regex s_tagStrip = new Regex(@"<[^>]*>", RegexOptions.Compiled);
		private static readonly Regex s_imgTag = new Regex(@"<img\b[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex s_recindex = new Regex(@"\s+recindex\s*=\s*([""']?)0*(\d+)\1", RegexOptions.Compiled | RegexOptions.IgnoreCase);
		private static readonly Regex s_src = new Regex(@"\ssrc\s*=", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		public BookMetadata Metadata { get; }

		public IReadOnlyList<BookChapter> Chapters { get; }

		public MobiBookSource(string filePath)
		{
			byte[] fileBytes = File.ReadAllBytes(filePath);
			var pdb = new PalmDbReader(fileBytes);
			if (pdb.Records.Count == 0)
			{
				throw new InvalidDataException($"'{filePath}' contains no PalmDB records.");
			}

			var header = new MobiHeaderReader(pdb.Records[0]);

			if (header.EncryptionType != 0)
			{
				throw new NotSupportedException($"'{filePath}' is DRM-protected and cannot be read.");
			}

			if (header.CompressionType != 1 && header.CompressionType != 2)
			{
				throw new NotSupportedException($"'{filePath}' uses an unsupported text compression scheme (type {header.CompressionType} - Huffman/CDIC compression is not implemented).");
			}

			string html = InlineImages(DecodeTextRecords(pdb, header), pdb, header);
			if (string.IsNullOrWhiteSpace(html))
			{
				throw new InvalidDataException($"'{filePath}' produced no readable text content (possibly a pure-KF8 file with no MOBI6-compatible fallback stream - see MobiBookSource's own doc comment).");
			}

			Metadata = new BookMetadata
			{
				Title = string.IsNullOrWhiteSpace(header.Title) ? Path.GetFileNameWithoutExtension(filePath) : header.Title,
				Author = header.Author,
				SeriesName = null,
				Publisher = header.Publisher,
				LanguageISO = header.Language,
				ISBN = BookMetadataParsing.ExtractIsbn(header.Isbn),
				Description = header.Description,
				Genres = BookMetadataParsing.CleanList(header.Subjects),
				CoverImageBytes = header.CoverRecordIndex is { } coverIndex && coverIndex >= 0 && coverIndex < pdb.Records.Count
					? pdb.Records[coverIndex]
					: null,
			};

			Chapters = SplitIntoChapters(html);
		}

		private static string DecodeTextRecords(PalmDbReader pdb, MobiHeaderReader header)
		{
			var builder = new StringBuilder();
			int lastTextRecord = Math.Min(header.TextRecordCount, pdb.Records.Count - 1);
			for (int i = 1; i <= lastTextRecord; i++)
			{
				byte[] raw = pdb.Records[i];
				byte[] decompressed = header.CompressionType == 2 ? PalmDocDecompressor.Decompress(raw) : raw;
				builder.Append(header.TextEncodingCodePage == 1252 ? Cp1252Decoder.GetString(decompressed) : Encoding.UTF8.GetString(decompressed));
			}

			return builder.ToString();
		}

		internal static string InlineImages(string html, PalmDbReader pdb, MobiHeaderReader header)
		{
			if (header.FirstImageRecordIndex is not { } firstImage)
			{
				return html;
			}

			return s_imgTag.Replace(html, tag =>
			{
				var recindex = s_recindex.Match(tag.Value);
				if (!recindex.Success || s_src.IsMatch(tag.Value) || !int.TryParse(recindex.Groups[2].Value, out int number) || number < 1)
				{
					return tag.Value;
				}

				int record = firstImage + number - 1;
				if (record >= pdb.Records.Count || ImageMimeType(pdb.Records[record]) is not { } mime)
				{
					return tag.Value;
				}

				string dataUri = $"data:{mime};base64,{Convert.ToBase64String(pdb.Records[record])}";
				return tag.Value.Remove(recindex.Index, recindex.Length).Insert(4, $" src=\"{dataUri}\"");
			});
		}

		private static string? ImageMimeType(byte[] data)
		{
			if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return "image/jpeg";
			if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47) return "image/png";
			if (data.Length >= 6 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38) return "image/gif";
			if (data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D) return "image/bmp";
			return null;
		}

		private static List<BookChapter> SplitIntoChapters(string html)
		{
			string[] pagebreakChunks = s_pagebreakMarker.Split(html);
			string[] chunks = pagebreakChunks.Length > 1 ? pagebreakChunks : s_headingSplit.Split(html);

			var chapters = new List<BookChapter>();
			int index = 0;
			foreach (string chunk in chunks)
			{
				var paragraphs = HtmlProseExtractor.ExtractParagraphs(chunk);
				if (paragraphs.Count == 0 && chunk.IndexOf("data:image", StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}

				index++;
				string title = ExtractHeadingText(chunk) ?? $"Chapter {index}";
				chapters.Add(new BookChapter { Title = title, Paragraphs = paragraphs, Html = chunk });
			}

			if (chapters.Count == 0)
			{
				var paragraphs = HtmlProseExtractor.ExtractParagraphs(html);
				if (paragraphs.Count > 0)
				{
					chapters.Add(new BookChapter { Title = "Chapter 1", Paragraphs = paragraphs, Html = html });
				}
			}

			return chapters;
		}

		private static string? ExtractHeadingText(string chunk)
		{
			var match = s_headingText.Match(chunk);
			if (!match.Success)
			{
				return null;
			}

			string stripped = s_tagStrip.Replace(match.Groups[1].Value, string.Empty);
			string decoded = System.Net.WebUtility.HtmlDecode(stripped).Trim();
			return decoded.Length > 0 ? decoded : null;
		}

		public void Dispose()
		{
		}
	}
}
