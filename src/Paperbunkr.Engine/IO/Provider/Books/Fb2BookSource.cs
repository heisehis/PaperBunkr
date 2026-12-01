#nullable enable annotations
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public sealed class Fb2BookSource : IBookTextSource
	{
		public BookMetadata Metadata { get; }

		public IReadOnlyList<BookChapter> Chapters { get; }

		public Fb2BookSource(string filePath)
		{
			using Stream fileStream = OpenContentStream(filePath);
			using XmlReader reader = XmlReader.Create(fileStream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });

			XElement? descriptionElement = null;
			XElement? bodyElement = null;
			var binaries = new Dictionary<string, (string Base64, string ContentType)>(StringComparer.OrdinalIgnoreCase);

			reader.MoveToContent();
			if (!string.Equals(reader.LocalName, "FictionBook", StringComparison.Ordinal))
			{
				throw new InvalidDataException($"'{filePath}' is not a FictionBook (FB2) file - expected a root <FictionBook> element, found <{reader.LocalName}>.");
			}

			reader.ReadStartElement();
			while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF)
			{
				if (reader.NodeType != XmlNodeType.Element)
				{
					reader.Read();
					continue;
				}

				switch (reader.LocalName)
				{
					case "description" when descriptionElement is null:
						descriptionElement = (XElement)XNode.ReadFrom(reader);
						break;

					case "body" when bodyElement is null && reader.GetAttribute("name") is null:
						bodyElement = (XElement)XNode.ReadFrom(reader);
						break;

					case "binary":
						string? id = reader.GetAttribute("id");
						string? contentType = reader.GetAttribute("content-type");
						var binaryElement = (XElement)XNode.ReadFrom(reader);
						if (!string.IsNullOrEmpty(id))
						{
							binaries[id] = (binaryElement.Value, string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType);
						}

						break;

					default:
						reader.Skip();
						break;
				}
			}

			if (bodyElement is null && fileStream.CanSeek)
			{
				bodyElement = RescanForAnyBody(filePath);
			}

			Metadata = BuildMetadata(descriptionElement, binaries, filePath);
			Chapters = bodyElement is null
				? Array.Empty<BookChapter>()
				: BuildChapters(bodyElement, binaries);
		}

		private static XElement? RescanForAnyBody(string filePath)
		{
			using Stream fileStream = OpenContentStream(filePath);
			using XmlReader reader = XmlReader.Create(fileStream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
			reader.MoveToContent();
			reader.ReadStartElement();
			while (reader.NodeType != XmlNodeType.EndElement && !reader.EOF)
			{
				if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "body")
				{
					return (XElement)XNode.ReadFrom(reader);
				}

				if (reader.NodeType == XmlNodeType.Element)
				{
					reader.Skip();
				}
				else
				{
					reader.Read();
				}
			}

			return null;
		}

		private static Stream OpenContentStream(string filePath)
		{
			var fileBytes = new byte[2];
			using (var probe = File.OpenRead(filePath))
			{
				int read = probe.Read(fileBytes, 0, 2);
				if (read < 2)
				{
					throw new InvalidDataException($"'{filePath}' is too short to be a valid FB2 file.");
				}
			}

			bool isZip = fileBytes[0] == 'P' && fileBytes[1] == 'K';
			if (!isZip)
			{
				return File.OpenRead(filePath);
			}

			using var archive = ZipFile.OpenRead(filePath);
			var entry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith(".fb2", StringComparison.OrdinalIgnoreCase))
				?? archive.Entries.FirstOrDefault(e => e.Length > 0);
			if (entry is null)
			{
				throw new InvalidDataException($"'{filePath}' is a zip file but contains no .fb2 entry.");
			}

			var buffer = new MemoryStream();
			using (var entryStream = entry.Open())
			{
				entryStream.CopyTo(buffer);
			}

			buffer.Position = 0;
			return buffer;
		}

		private static BookMetadata BuildMetadata(XElement? description, Dictionary<string, (string Base64, string ContentType)> binaries, string filePath)
		{
			XElement? titleInfo = description?.Elements().FirstOrDefault(e => e.Name.LocalName == "title-info");

			string title = titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "book-title")?.Value.Trim() is { Length: > 0 } t
				? t
				: Path.GetFileNameWithoutExtension(filePath);

			XElement? authorElement = titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "author");
			string? author = authorElement is null ? null : BuildAuthorName(authorElement);

			XElement? sequenceElement = titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "sequence");
			string? seriesName = sequenceElement?.Attributes().FirstOrDefault(a => a.Name.LocalName == "name")?.Value;
			seriesName = string.IsNullOrWhiteSpace(seriesName) ? null : seriesName;

			byte[]? coverBytes = null;
			XElement? coverpage = titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "coverpage");
			string? coverRef = coverpage?.Elements().FirstOrDefault(e => e.Name.LocalName == "image")
				?.Attributes().FirstOrDefault(a => a.Name.LocalName == "href")?.Value;
			if (!string.IsNullOrEmpty(coverRef))
			{
				string coverId = coverRef.TrimStart('#');
				if (binaries.TryGetValue(coverId, out var coverBinary))
				{
					try
					{
						coverBytes = Convert.FromBase64String(coverBinary.Base64.Trim());
					}
					catch (FormatException)
					{
						coverBytes = null;
					}
				}
			}

			string? sequenceNumber = sequenceElement?.Attributes().FirstOrDefault(a => a.Name.LocalName == "number")?.Value;
			XElement? publishInfo = description?.Elements().FirstOrDefault(e => e.Name.LocalName == "publish-info");
			string? annotation = titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "annotation")?.Value;
			var genres = titleInfo?.Elements().Where(e => e.Name.LocalName == "genre").Select(e => e.Value);

			return new BookMetadata
			{
				Title = title,
				Author = author,
				SeriesName = seriesName,
				SeriesIndex = seriesName is null ? null : BookMetadataParsing.ParseIndex(sequenceNumber),
				Publisher = BookMetadataParsing.NullIfBlank(publishInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "publisher")?.Value),
				LanguageISO = BookMetadataParsing.NullIfBlank(titleInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "lang")?.Value),
				ISBN = BookMetadataParsing.ExtractIsbn(publishInfo?.Elements().FirstOrDefault(e => e.Name.LocalName == "isbn")?.Value),
				Description = BookMetadataParsing.NullIfBlank(annotation is null ? null : System.Text.RegularExpressions.Regex.Replace(annotation, @"\s+", " ")),
				Genres = BookMetadataParsing.CleanList(genres),
				CoverImageBytes = coverBytes,
			};
		}

		private static string? BuildAuthorName(XElement authorElement)
		{
			string? first = authorElement.Elements().FirstOrDefault(e => e.Name.LocalName == "first-name")?.Value.Trim();
			string? middle = authorElement.Elements().FirstOrDefault(e => e.Name.LocalName == "middle-name")?.Value.Trim();
			string? last = authorElement.Elements().FirstOrDefault(e => e.Name.LocalName == "last-name")?.Value.Trim();

			string full = string.Join(" ", new[] { first, middle, last }.Where(s => !string.IsNullOrWhiteSpace(s)));
			if (full.Length > 0)
			{
				return full;
			}

			string? nickname = authorElement.Elements().FirstOrDefault(e => e.Name.LocalName == "nickname")?.Value.Trim();
			return string.IsNullOrWhiteSpace(nickname) ? null : nickname;
		}

		private static List<BookChapter> BuildChapters(XElement body, Dictionary<string, (string Base64, string ContentType)> binaries)
		{
			var chapters = new List<BookChapter>();
			var topLevelSections = body.Elements().Where(e => e.Name.LocalName == "section").ToList();

			if (topLevelSections.Count == 0)
			{
				var paragraphs = new List<BookParagraph>();
				CollectParagraphs(body, paragraphs, includeOwnTitle: false);
				return paragraphs.Count > 0
					? new List<BookChapter> { new BookChapter { Title = "Chapter 1", Paragraphs = paragraphs, Html = BuildHtml(body, binaries, includeOwnTitle: false) } }
					: chapters;
			}

			int index = 0;
			foreach (var section in topLevelSections)
			{
				index++;
				string title = ExtractSectionTitle(section) ?? $"Chapter {index}";

				var paragraphs = new List<BookParagraph>();
				CollectParagraphs(section, paragraphs, includeOwnTitle: false);

				chapters.Add(new BookChapter { Title = title, Paragraphs = paragraphs, Html = BuildHtml(section, binaries, includeOwnTitle: false) });
			}

			return chapters;
		}

		private static string BuildHtml(XElement section, Dictionary<string, (string Base64, string ContentType)> binaries, bool includeOwnTitle)
		{
			var html = new StringBuilder();

			if (includeOwnTitle && ExtractSectionTitle(section) is { } title)
			{
				html.Append("<h2>").Append(System.Net.WebUtility.HtmlEncode(title)).Append("</h2>");
			}

			foreach (var child in section.Elements())
			{
				switch (child.Name.LocalName)
				{
					case "p":
						html.Append("<p>").Append(BuildParagraphHtml(child)).Append("</p>");
						break;

					case "image":
						AppendImageTag(html, child, binaries);
						break;

					case "section":
						html.Append(BuildHtml(child, binaries, includeOwnTitle: true));
						break;
				}
			}

			return html.ToString();
		}

		private static void AppendImageTag(StringBuilder html, XElement imageElement, Dictionary<string, (string Base64, string ContentType)> binaries)
		{
			string? href = imageElement.Attributes().FirstOrDefault(a => a.Name.LocalName == "href")?.Value;
			if (string.IsNullOrEmpty(href))
			{
				return;
			}

			string id = href.TrimStart('#');
			if (!binaries.TryGetValue(id, out var binary))
			{
				return;
			}

			html.Append("<img src=\"data:").Append(binary.ContentType).Append(";base64,").Append(binary.Base64.Trim()).Append("\" />");
		}

		private static string? ExtractSectionTitle(XElement section)
		{
			XElement? titleElement = section.Elements().FirstOrDefault(e => e.Name.LocalName == "title");
			if (titleElement is null)
			{
				return null;
			}

			string joined = string.Join(" ", titleElement.Elements()
				.Where(e => e.Name.LocalName == "p")
				.Select(p => p.Value.Trim())
				.Where(s => s.Length > 0));

			return joined.Length > 0 ? joined : null;
		}

		private static void CollectParagraphs(XElement section, List<BookParagraph> into, bool includeOwnTitle)
		{
			if (includeOwnTitle && ExtractSectionTitle(section) is { } title)
			{
				into.Add(new BookParagraph { Text = title });
			}

			foreach (var child in section.Elements())
			{
				switch (child.Name.LocalName)
				{
					case "p":
						var paragraph = ExtractParagraph(child);
						if (paragraph.Text.Length > 0)
						{
							into.Add(paragraph);
						}

						break;

					case "section":
						CollectParagraphs(child, into, includeOwnTitle: true);
						break;
				}
			}
		}

		private static BookParagraph ExtractParagraph(XElement p)
		{
			var text = new StringBuilder();
			var spans = new List<BookTextSpan>();

			void Walk(XElement element)
			{
				bool isItalic = element.Name.LocalName == "emphasis";
				bool isBold = element.Name.LocalName == "strong";
				int start = text.Length;

				foreach (var node in element.Nodes())
				{
					if (node is XText textNode)
					{
						text.Append(CollapseWhitespace(textNode.Value));
					}
					else if (node is XElement nested)
					{
						Walk(nested);
					}
				}

				if (isItalic && text.Length > start)
				{
					spans.Add(new BookTextSpan(start, text.Length - start, false, true));
				}

				if (isBold && text.Length > start)
				{
					spans.Add(new BookTextSpan(start, text.Length - start, true, false));
				}
			}

			Walk(p);

			return new BookParagraph { Text = text.ToString().Trim(), Spans = spans };
		}

		private static string BuildParagraphHtml(XElement p)
		{
			var html = new StringBuilder();

			void Walk(XElement element)
			{
				bool isItalic = element.Name.LocalName == "emphasis";
				bool isBold = element.Name.LocalName == "strong";

				if (isItalic) html.Append("<em>");
				if (isBold) html.Append("<strong>");

				foreach (var node in element.Nodes())
				{
					if (node is XText textNode)
					{
						html.Append(System.Net.WebUtility.HtmlEncode(CollapseWhitespace(textNode.Value)));
					}
					else if (node is XElement nested)
					{
						Walk(nested);
					}
				}

				if (isBold) html.Append("</strong>");
				if (isItalic) html.Append("</em>");
			}

			Walk(p);
			return html.ToString();
		}

		private static string CollapseWhitespace(string value) =>
			System.Text.RegularExpressions.Regex.Replace(value, @"\s+", " ");

		public void Dispose()
		{
		}
	}
}
