using System;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Readers
{
	public interface IComicAccessorSession : IDisposable
	{
		int Count { get; }

		byte[] ReadEntryBytes(string entryName);
	}
}
