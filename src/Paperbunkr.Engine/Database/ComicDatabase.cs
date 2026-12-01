using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using cYo.Common;
using cYo.Common.Collections;
using cYo.Common.IO;
using cYo.Common.Localize;
using cYo.Common.Threading;
using cYo.Common.Xml;
using cYo.Projects.ComicRack.Engine.Database.Storage;
using ICSharpCode.SharpZipLib.Zip;
using cYo.Common.Windows.Forms;

namespace cYo.Projects.ComicRack.Engine.Database
{
	[Serializable]
	public class ComicDatabase : ComicLibrary, IBlackList
	{
		private readonly WatchFolderCollection ownWatchFolders;

		[NonSerialized]
		private ComicStorage comicStorage;

		[NonSerialized]
		private ComicBookContainerUndo undo;

		private WatchFolderCollection watchFolders = new WatchFolderCollection();

		private HashSet<string> blackList = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		public static int BackupCount = 10;

		private const string BackupDatabaseName = "ComicDb.xml";

		private const string ThumbnailsBackupFolder = "Thumbnails";

		[XmlIgnore]
		public ComicStorage ComicStorage
		{
			get
			{
				return comicStorage;
			}
			set
			{
				comicStorage = value;
			}
		}

		[XmlIgnore]
		public ComicBookContainerUndo Undo
		{
			get
			{
				return undo;
			}
			set
			{
				undo = value;
			}
		}

		public WatchFolderCollection WatchFolders => watchFolders;

		[XmlArrayItem("File")]
		public HashSet<string> BlackList => blackList;

		public ComicDatabase(bool enableWatchfolders)
		{
			ownWatchFolders = watchFolders;
			if (enableWatchfolders)
			{
				watchFolders.Changed += watchFolders_Changed;
			}
			Undo = new ComicBookContainerUndo
			{
				Container = this
			};
		}

		public ComicDatabase()
			: this(enableWatchfolders: true)
		{
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				ownWatchFolders.Changed -= watchFolders_Changed;
				ownWatchFolders.ForEach(delegate(WatchFolder wf)
				{
					wf.Dispose();
				});
				if (ComicStorage != null)
				{
					ComicStorage.Dispose();
				}
			}
			base.Dispose(disposing);
		}

		private void watchFolders_Changed(object sender, SmartListChangedEventArgs<WatchFolder> e)
		{
			switch (e.Action)
			{
			case SmartListAction.Insert:
				e.Item.FileSystemWatcher.Renamed += watcherRenamedNotification;
				break;
			case SmartListAction.Remove:
				e.Item.FileSystemWatcher.Renamed -= watcherRenamedNotification;
				break;
			}
		}

		private void watcherRenamedNotification(object sender, RenamedEventArgs e)
		{
			try
			{
				if (Directory.Exists(e.FullPath))
				{
					foreach (ComicBook book in base.Books)
					{
						if (book.FilePath.StartsWith(e.OldFullPath, StringComparison.OrdinalIgnoreCase))
						{
							book.FilePath = e.FullPath + book.FilePath.Substring(e.OldFullPath.Length);
						}
					}
				}
				else if (string.Equals(Path.GetExtension(e.OldFullPath), Path.GetExtension(e.FullPath), StringComparison.OrdinalIgnoreCase))
				{
					ComicBook comicBook = base.Books[e.OldFullPath];
					if (comicBook != null)
					{
						comicBook.FilePath = e.FullPath;
					}
				}
			}
			catch (PathTooLongException)
			{
			}
		}

		public void AddToBlackList(string path)
		{
			using (ItemMonitor.Lock(blackList))
			{
				if (!blackList.Contains(path))
				{
					blackList.Add(path);
					base.IsDirty = true;
				}
			}
		}

		public static ComicDatabase LoadXml(string file, Func<Stream, ComicDatabase> deserializer, Action<int> progress = null)
		{
			try
			{
				if (!File.Exists(file))
				{
					return CreateNew();
				}
				using (FileStream fileStream = File.OpenRead(file))
				{
					if (progress == null)
					{
						return deserializer(fileStream);
					}
					long len = fileStream.Length;
					long total = 0L;
					int percent = 0;
					ProgressStream progressStream = new ProgressStream(fileStream, baseStreamOwned: false);
					progressStream.DataRead += delegate(object sender, ProgressStreamReadEventArgs e)
					{
						total += e.Count;
						int num = (int)(total * 100 / len);
						if (num != percent)
						{
							percent = num;
							progress(percent);
						}
					};
					return deserializer(progressStream);
				}
			}
			catch (Exception inner)
			{
				throw new FileLoadException("Could not open the Database", inner);
			}
		}

		public static ComicDatabase CreateNew()
		{
			ComicDatabase comicDatabase = new ComicDatabase();
			comicDatabase.InitializeDefaultLists();
			return comicDatabase;
		}

		public void Save(string file, Action<Stream> serializer, bool commitCache = true)
		{
			string text = file + ".bak";
			try
			{
				if (commitCache)
				{
					base.ComicLists.GetItems<ComicListItem>().ForEach(delegate(ComicListItem cli)
					{
						cli.StoreCache();
					});
				}
				using (ItemMonitor.Lock(BlackList))
				{
					using (FileStream obj = File.Create(text))
					{
						serializer(obj);
					}
				}
			}
			catch
			{
				FileUtility.SafeDelete(text);
				throw;
			}
			File.Copy(text, file, overwrite: true);
			base.IsDirty = false;
		}

		public void SaveXml(string file, bool commitCache = true)
		{
			Save(file, delegate(Stream fs)
			{
				XmlUtility.Store(fs, this, compressed: false);
			}, commitCache);
		}

		public static void Backup(string backupFile, string databaseFile, string customThumbnailsFolder)
		{
			using (ZipFile zipFile = ZipFile.Create(backupFile))
			{
				zipFile.BeginUpdate();
				zipFile.SetComment("ComicRack Backup");
				zipFile.Add(databaseFile, Path.GetFileName(databaseFile));
				string[] files = Directory.GetFiles(customThumbnailsFolder);
				foreach (string text in files)
				{
					zipFile.Add(text, Path.Combine(ThumbnailsBackupFolder, Path.GetFileName(text)));
				}
				zipFile.CommitUpdate();
			}
		}
	}
}
