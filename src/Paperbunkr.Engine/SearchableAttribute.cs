using System;
using System.Linq;
using System.Reflection;

namespace cYo.Projects.ComicRack.Engine
{
	[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
	public class SearchableAttribute : Attribute
	{
		public bool Searchable
		{
			get;
			private set;
		}

		public SearchableAttribute(bool searchable)
		{
			Searchable = searchable;
		}

		public SearchableAttribute()
			: this(searchable: true)
		{
		}
	}
}
