using System;
using System.Collections.Generic;
using System.Linq;
using cYo.Common.Collections;
using cYo.Common.ComponentModel;
using cYo.Common.Localize;

namespace cYo.Projects.ComicRack.Engine.Database
{
	[Serializable]
	public class ComicIdListItem : ShareableComicListItem, IEditableComicBookListProvider, IComicBookListProvider, ILiteComponent, IDisposable, IIdentity, IComicBookList
	{
		private readonly SmartList<Guid> bookIds = new SmartList<Guid>();

		public SmartList<Guid> BookIds => bookIds;

		public bool IsLibrary => false;

		public override bool CustomCacheStorage => true;

		public ComicIdListItem(string name)
		{
			base.Name = name;
		}

		public ComicIdListItem()
			: this(TR.Default["New", "New"])
		{
		}

		public ComicIdListItem(ComicListItem item, Func<ComicBook, bool> predicate = null)
		{
			base.Name = item.Name;
			base.Description = item.Description;
			base.Display = item.Display;
			if (item is ComicIdListItem && predicate == null)
			{
				BookIds.AddRange(((ComicIdListItem)item).BookIds);
				return;
			}
			BookIds.AddRange(from cb in item.GetBooks()
				where predicate == null || predicate(cb)
				select cb.Id);
		}

		protected override IEnumerable<ComicBook> OnGetBooks()
		{
			HashSet<ComicBook> hashSet = new HashSet<ComicBook>();
			if (Library != null && Library.Books != null)
			{
				List<Guid> list = null;
				List<Guid> list2 = null;
				foreach (Guid bookId in bookIds)
				{
					ComicBook comicBook = Library.Books[bookId];
					if (comicBook != null)
					{
						if (hashSet.Contains(comicBook))
						{
							if (list2 == null)
							{
								list2 = new List<Guid>();
							}
							list2.Add(bookId);
						}
						hashSet.Add(comicBook);
					}
					else
					{
						if (list == null)
						{
							list = new List<Guid>();
						}
						list.Add(bookId);
					}
				}
				if (list != null)
				{
					bookIds.RemoveRange(list);
				}
				if (list2 != null)
				{
					bookIds.RemoveRange(list2);
				}
			}
			return hashSet;
		}

		public int Add(ComicBook comicBook)
		{
			return Insert(bookIds.Count, comicBook);
		}

		public int Insert(int index, ComicBook comicBook)
		{
			int num = bookIds.IndexOf(comicBook.Id);
			if (num != index)
			{
				if (num != -1)
				{
					bookIds.RemoveAt(num);
					if (index > bookIds.Count)
					{
						index = bookIds.Count;
					}
					if (num < index)
					{
						index--;
					}
				}
				bookIds.Insert(index, comicBook.Id);
				Refresh();
			}
			return index;
		}

		public bool Remove(ComicBook comicBook)
		{
			bool flag = bookIds.Remove(comicBook.Id);
			if (flag)
			{
				Refresh();
			}
			return flag;
		}

		public override object Clone()
		{
			return new ComicIdListItem(this);
		}

		protected override IEnumerable<ComicBook> OnCacheMatch(IEnumerable<ComicBook> cbl)
		{
			return cbl.Where((ComicBook cb) => BookIds.Contains(cb.Id));
		}

		protected override bool OnRetrieveCustomCache(HashSet<ComicBook> books)
		{
			InvokeGetBooks().ForEach(delegate(ComicBook b)
			{
				books.Add(b);
			});
			return true;
		}
	}
}
