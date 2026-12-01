using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public static class BlockIdInjector
	{
		private static readonly Regex s_blockOpenTag = new Regex(
			@"<(p|h1|h2|h3|h4|h5|h6|li|blockquote)\b([^>]*)>",
			RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex s_hasIdAttribute = new Regex(
			@"\bid\s*=", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex s_idValue = new Regex(
			@"\bid\s*=\s*([""'])(.*?)\1", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex s_anyTag = new Regex(@"<[^>]*>", RegexOptions.Compiled);

		private static readonly Regex s_whitespace = new Regex(@"\s+", RegexOptions.Compiled);

		public static string Inject(string html)
		{
			int counter = 0;

			return s_blockOpenTag.Replace(html, match =>
			{
				string tagName = match.Groups[1].Value;
				string attributes = match.Groups[2].Value;

				if (s_hasIdAttribute.IsMatch(attributes))
				{
					return match.Value;
				}

				counter++;
				return $"<{tagName}{attributes} id=\"pb-p{counter}\">";
			});
		}

		public static IReadOnlyList<(string Id, string Text)> Blocks(string injectedHtml)
		{
			var blocks = new List<(string Id, string Text)>();
			var matches = s_blockOpenTag.Matches(injectedHtml);
			for (int i = 0; i < matches.Count; i++)
			{
				var id = s_idValue.Match(matches[i].Groups[2].Value);
				if (!id.Success)
				{
					continue;
				}

				int start = matches[i].Index + matches[i].Length;
				int end = i + 1 < matches.Count ? matches[i + 1].Index : injectedHtml.Length;
				string text = CollapseWhitespace(WebUtility.HtmlDecode(s_anyTag.Replace(injectedHtml.Substring(start, end - start), " ")));
				blocks.Add((id.Groups[2].Value, text));
			}

			return blocks;
		}

		public static string CollapseWhitespace(string text) => s_whitespace.Replace(text, " ").Trim();
	}
}
