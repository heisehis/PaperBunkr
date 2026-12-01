using System;
using System.Collections.Generic;
using cYo.Common.Threading;

namespace cYo.Projects.ComicRack.Engine
{
	[Serializable]
	public class ComicPageInfoCollection : List<ComicPageInfo>
	{
		public ComicPageInfo FindByImageIndex(int imageIndex)
		{
			return Find((ComicPageInfo cpi) => cpi.ImageIndex == imageIndex);
		}

		public bool PagesAreEqual(ComicPageInfoCollection pages)
		{
			if (base.Count != pages.Count)
			{
				return false;
			}
			for (int i = 0; i < base.Count; i++)
			{
				if (!object.Equals(base[i], pages[i]))
				{
					return false;
				}
			}
			return true;
		}

		public void ResetPageSequence()
		{
			Sort((ComicPageInfo a, ComicPageInfo b) => a.ImageIndex.CompareTo(b.ImageIndex));
		}
	}
}
