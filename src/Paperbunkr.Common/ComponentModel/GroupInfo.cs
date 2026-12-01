using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using cYo.Common.Localize;
using cYo.Common.Text;

namespace cYo.Common.ComponentModel
{
	public class GroupInfo : IGroupInfo, IComparable<IGroupInfo>
	{
		public static readonly TR TRGroup = TR.Load("Groups");

		public static readonly string Unspecified = TR.Default["Unspecified", "Unspecified"];

		private static readonly string[] DateGroups = TRGroup.GetStrings("DateGroups", "Never|Today|Yesterday|Two Days Ago|Three Days Ago|This Week|Last Week|Two Weeks Ago|Three Weeks Ago|This Month|Last Month|Two Months ago|Three Months ago|Four Months ago|Five Months ago|Six Months ago|This Year|Last Year|Two Years ago|Three Years ago|Older than Three Years|Next Year|In the Future", '|');

		private static readonly string[] alphabetCaptions = TRGroup.GetStrings("AlphabetGroups", "0-9|A|B|C|D|E|F|G|H|I|J|K|L|M|N|O|P|Q|R|S|T|U|V|W|X|Y|Z|Other", '|');

		private static readonly string[] sizeGroups = TRGroup.GetStrings("SizeGroups", "Empty|Very Small|Small|Medium|Big|Huge", '|');

		public object Key
		{
			get;
			set;
		}

		public int Index
		{
			get;
			set;
		}

		public string Caption
		{
			get;
			set;
		}

		public GroupInfo(object key, string caption, int index = -1)
		{
			Key = key;
			Caption = caption;
			Index = index;
		}

		public GroupInfo(string caption, int index)
			: this(caption, caption, index)
		{
		}

		public GroupInfo(string caption)
			: this(caption, caption)
		{
		}

		public static string CompressedName(string text)
		{
			if (string.IsNullOrEmpty(text))
				return string.Empty;

			StringBuilder stringBuilder = new StringBuilder();
			string[] array = text.Split(StringUtility.CommonSeparators);
			foreach (string text2 in array)
			{
				if (!string.IsNullOrEmpty(text2) && !text2.IsArticle())
					stringBuilder.Append(text2);

			}
			return stringBuilder.ToString();
		}

		public static int Compare(IGroupInfo x, IGroupInfo y)
		{
			if (x == null && y == null)
				return 0;

			if (x == null)
				return -1;

			if (y == null)
				return 1;

			if (x.Index == y.Index)
				return ExtendedStringComparer.Compare(x.Caption, y.Caption, ExtendedStringComparison.IgnoreArticles | ExtendedStringComparison.IgnoreCase);

			return x.Index.CompareTo(y.Index);
		}

		public int CompareTo(IGroupInfo other)
		{
			return Compare(this, other);
		}
	}
}
