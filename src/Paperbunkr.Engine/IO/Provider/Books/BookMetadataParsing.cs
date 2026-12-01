#nullable enable annotations
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books
{
	public static class BookMetadataParsing
	{
		private static readonly Regex s_isbnCandidate = new Regex(@"(?<![0-9Xx])(?:97[89][\s\-]?)?(?:[0-9][\s\-]?){9}[0-9Xx](?![0-9Xx])", RegexOptions.Compiled);

		public static string? ExtractIsbn(string? text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}

			foreach (Match match in s_isbnCandidate.Matches(text))
			{
				string digits = new string(match.Value.Where(c => char.IsDigit(c) || c == 'X' || c == 'x').ToArray()).ToUpperInvariant();
				if (digits.Length == 13 && IsValidIsbn13(digits))
				{
					return digits;
				}

				if (digits.Length == 10 && IsValidIsbn10(digits))
				{
					return digits;
				}
			}

			return null;
		}

		private static bool IsValidIsbn13(string digits)
		{
			if (!digits.All(char.IsDigit))
			{
				return false;
			}

			int sum = 0;
			for (int i = 0; i < 12; i++)
			{
				sum += (digits[i] - '0') * (i % 2 == 0 ? 1 : 3);
			}

			return (10 - (sum % 10)) % 10 == digits[12] - '0';
		}

		private static bool IsValidIsbn10(string digits)
		{
			int sum = 0;
			for (int i = 0; i < 10; i++)
			{
				char c = digits[i];
				int value;
				if (c == 'X' && i == 9)
				{
					value = 10;
				}
				else if (char.IsDigit(c))
				{
					value = c - '0';
				}
				else
				{
					return false;
				}

				sum += value * (10 - i);
			}

			return sum % 11 == 0;
		}

		public static float? ParseIndex(string? text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}

			return float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f && !float.IsInfinity(value)
				? value
				: null;
		}

		public static float? FromCalibreRating(string? text)
		{
			if (!float.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float raw) || raw <= 0f || raw > 10f)
			{
				return null;
			}

			return (float)(Math.Round(raw) / 2d);
		}

		public static IReadOnlyList<string> CleanList(IEnumerable<string?>? values)
		{
			if (values is null)
			{
				return Array.Empty<string>();
			}

			return values
				.Select(v => v?.Trim())
				.Where(v => !string.IsNullOrEmpty(v))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToList()!;
		}

		public static IReadOnlyList<string> SplitKeywords(string? text) =>
			string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : CleanList(text.Split(new[] { ',', ';' }));

		public static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
	}
}
