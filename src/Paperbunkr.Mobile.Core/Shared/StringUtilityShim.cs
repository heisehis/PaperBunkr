// Shim for the one member of cYo.Common.Text.StringUtility that the linked ExtendedStringComparer uses.
// Source: src/Paperbunkr.Common/Text/StringUtility.cs (IndexAfterArticle, and the articlesWithSpaces array
// that its static constructor builds from the default Articles = "the, der, die, das, le, la, les, l'":
// each article gets a trailing space unless it already ends in an apostrophe).
// Only reached with ExtendedStringComparison.IgnoreArticles, which page ordering does not use.
// Deviation: the desktop lets the user change the article list; mobile always uses the default.
namespace cYo.Common.Text
{
	internal static class StringUtility
	{
		private static readonly string[] articlesWithSpaces = { "the ", "der ", "die ", "das ", "le ", "la ", "les ", "l'" };

		public static int IndexAfterArticle(this string s)
		{
			for (int i = 0; i < articlesWithSpaces.Length; i++)
			{
				string text = articlesWithSpaces[i];
				if (s.StartsWith(text, StringComparison.OrdinalIgnoreCase))
				{
					return text.Length;
				}
			}
			return 0;
		}
	}
}
