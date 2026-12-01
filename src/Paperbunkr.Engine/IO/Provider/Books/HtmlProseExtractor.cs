using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public static class HtmlProseExtractor
	{
		private static readonly Regex s_tokenPattern = new Regex(@"<[^>]*>|[^<]+", RegexOptions.Compiled);

		private static readonly Regex s_scriptOrStyleBlock =
			new Regex(@"<(script|style)\b[^>]*>.*?</\1>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

		private static readonly Regex s_bodyElement =
			new Regex(@"<body\b[^>]*>(.*)</body\s*>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

		private static readonly HashSet<string> s_paragraphBreakTags = new(StringComparer.OrdinalIgnoreCase)
		{
			"p", "div", "h1", "h2", "h3", "h4", "h5", "h6", "li", "br", "blockquote",
		};

		public static List<BookParagraph> ExtractParagraphs(string html)
		{
			var paragraphs = new List<BookParagraph>();
			if (string.IsNullOrWhiteSpace(html))
			{
				return paragraphs;
			}

			html = s_scriptOrStyleBlock.Replace(html, string.Empty);

			var bodyMatch = s_bodyElement.Match(html);
			if (bodyMatch.Success)
			{
				html = bodyMatch.Groups[1].Value;
			}

			var text = new StringBuilder();
			var spans = new List<BookTextSpan>();
			int boldStart = -1;
			int italicStart = -1;

			void FlushParagraph()
			{
				string trimmed = text.ToString().Trim();
				if (trimmed.Length > 0)
				{
					int leadingTrim = text.Length - text.ToString().TrimStart().Length;
					var adjustedSpans = new List<BookTextSpan>();
					foreach (var span in spans)
					{
						int start = Math.Max(0, span.Start - leadingTrim);
						int length = Math.Min(span.Length, trimmed.Length - start);
						if (length > 0)
						{
							adjustedSpans.Add(span with { Start = start, Length = length });
						}
					}

					paragraphs.Add(new BookParagraph { Text = trimmed, Spans = adjustedSpans });
				}

				text.Clear();
				spans.Clear();
			}

			foreach (Match token in s_tokenPattern.Matches(html))
			{
				string value = token.Value;
				if (value.Length == 0)
				{
					continue;
				}

				if (value[0] == '<')
				{
					string tagName = ParseTagName(value);
					bool isClosing = value.Length > 1 && value[1] == '/';

					if (s_paragraphBreakTags.Contains(tagName) && !isClosing)
					{
						FlushParagraph();
						continue;
					}

					if ((tagName == "b" || tagName == "strong") )
					{
						if (!isClosing)
						{
							boldStart = text.Length;
						}
						else if (boldStart >= 0)
						{
							spans.Add(new BookTextSpan(boldStart, text.Length - boldStart, true, false));
							boldStart = -1;
						}
					}
					else if (tagName == "i" || tagName == "em")
					{
						if (!isClosing)
						{
							italicStart = text.Length;
						}
						else if (italicStart >= 0)
						{
							spans.Add(new BookTextSpan(italicStart, text.Length - italicStart, false, true));
							italicStart = -1;
						}
					}

					continue;
				}

				string decoded = WebUtility.HtmlDecode(value);
				string collapsed = Regex.Replace(decoded, @"\s+", " ");
				text.Append(collapsed);
			}

			FlushParagraph();
			return paragraphs;
		}

		private static string ParseTagName(string tag)
		{
			int start = tag[1] == '/' ? 2 : 1;
			int end = start;
			while (end < tag.Length && !char.IsWhiteSpace(tag[end]) && tag[end] != '>' && tag[end] != '/')
			{
				end++;
			}

			return end > start ? tag.Substring(start, end - start).ToLowerInvariant() : string.Empty;
		}
	}
}
