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
