using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace cYo.Projects.ComicRack.Engine.Backup
{
	internal interface IBackupLocationProvider
	{
		IEnumerable<string> GetPaths();
		bool IsFile { get; }
		string BaseFolder { get; }
	}

	internal class BackupLocationProvider : IBackupLocationProvider
	{
		protected IEnumerable<string> paths;

		public bool IsFile { get; }
		public virtual string BaseFolder { get; }

		public BackupLocationProvider(IEnumerable<string> paths, bool isFile, string baseFolder)
		{
			this.paths = paths ?? throw new ArgumentNullException(nameof(paths));
			IsFile = isFile;
			BaseFolder = baseFolder ?? throw new ArgumentNullException(nameof(baseFolder));
		}

		public virtual IEnumerable<string> GetPaths()
		{
			var paths = this.paths;
			if (paths == null)
				return Enumerable.Empty<string>();

			return IsFile
				? paths.Where(File.Exists)
				: paths.Where(Directory.Exists);
		}
	}

	internal class FullBackupLocationProvider : BackupLocationProvider
	{
		string currentAppData, currentBaseAppData;
		string newBaseFolder;

		public override string BaseFolder => newBaseFolder;

		public FullBackupLocationProvider(IEnumerable<string> paths, bool isFile, string baseFolder, SystemPaths systemPaths)
			: base(paths, isFile, baseFolder)
		{
			this.newBaseFolder = baseFolder;
			string baseAppData = SystemPaths.GetApplicationDataPath(systemPaths.UseLocal, string.Empty);
			string appData = SystemPaths.GetApplicationDataPath(systemPaths.UseLocal, systemPaths.AlternateConfig);

			string baseLocalAppData = SystemPaths.GetLocalApplicationDataPath(systemPaths.UseLocal, string.Empty);
			string localAppData = SystemPaths.GetLocalApplicationDataPath(systemPaths.UseLocal, systemPaths.AlternateConfig);

			currentAppData = BaseFolder == appData ? appData : localAppData;
			currentBaseAppData = currentAppData == appData ? baseAppData : baseLocalAppData;

			if (ReplaceBasePath(BaseFolder, currentBaseAppData, currentAppData, out string newBaseFolder))
				this.newBaseFolder = newBaseFolder;
		}

		public override IEnumerable<string> GetPaths()
		{
			List<string> newPaths = new List<string>();
			foreach (string p in paths)
			{
				bool wasTouched = ReplaceBasePath(p, currentBaseAppData, currentAppData, out string fixedPath);
				newPaths.Add(fixedPath);

				if (fixedPath.StartsWith(currentBaseAppData))
				{
					string relativePath = fixedPath.Substring(currentBaseAppData.Length + 1);
					foreach(string ac in EnumerateAlternateConfig())
					{
						string configPath = Path.Combine(BaseFolder, "Configurations", ac, relativePath);
						newPaths.Add(configPath);
					}
				}
			}

			paths = newPaths;
			return base.GetPaths();
		}

		private static bool ReplaceBasePath(string path, string basePath, string configBasePath, out string newPath)
		{
			newPath = path;
			if (basePath != configBasePath && path.StartsWith(configBasePath))
			{
				newPath = path.Replace(configBasePath, basePath);
				return true;
			}
			return false;
		}

		private IEnumerable<string> EnumerateAlternateConfig()
		{
			try
			{
				if (Directory.Exists(currentBaseAppData))
					return Directory.EnumerateDirectories(Path.Combine(currentBaseAppData, "Configurations")).Select(f => new DirectoryInfo(f).Name);
			}
			catch
			{
			}
			return Enumerable.Empty<string>();
		}
	}
}
