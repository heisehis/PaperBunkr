using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using cYo.Common.IO;
using cYo.Common.Runtime;
using ICSharpCode.SharpZipLib.Zip;
using SysPath = System.IO.Path;

namespace cYo.Projects.ComicRack.Engine.Backup
{
	internal class BackupArchiveCreator
	{
		private readonly string appName;

		public BackupArchiveCreator()
		{
			this.appName = GetApplicationName();
		}

		public void CreateBackup(string backupLocation, IEnumerable<BackupFileEntry> files, IEnumerable<BackupOptions> backupTypes)
		{
			if (!files.Any())
				return;

			string backupFile = GenerateBackupFilePath(backupLocation);

			try
			{
				if (!Directory.Exists(backupLocation))
					Directory.CreateDirectory(backupLocation);

				using (ZipFile zipFile = ZipFile.Create(backupFile))
				{
					zipFile.BeginUpdate();
					zipFile.SetComment(CreateBackupComment(backupTypes));

					foreach (var file in files)
					{
						zipFile.Add(file.Path, file.RelativePath);
					}

					zipFile.CommitUpdate();
				}
			}
			catch (Exception)
			{
				throw;
			}
		}

		private string GenerateBackupFilePath(string backupLocation)
		{
			return Path.Combine(backupLocation, $"{appName} Backup - {FileUtility.MakeValidFilename($"{DateTime.Now:s}")}.zip");
		}

		private string CreateBackupComment(IEnumerable<BackupOptions> backupTypes)
		{
			var sb = new StringBuilder();
			sb.AppendLine($"ComicRack Backup done on {DateTime.Now:s}");
			sb.AppendLine();
			sb.AppendLine("Includes:");

			foreach (var type in backupTypes)
			{
				sb.AppendLine(type.ToString());
			}

			return sb.ToString();
		}

		private static string GetApplicationName()
		{
			return Path.GetFileNameWithoutExtension(Assembly.GetEntryAssembly().Location);
		}
	}

	internal class BackupFileEntry
	{
		private readonly string CommonApplicationDataPath = IniFile.CommonApplicationDataFolder;
		public string Path { get; set; }
		public string BasePath { get; set; }

		public string RelativePath
		{
			get
			{
				if (Path.StartsWith(BasePath))
				{
					return Path.Substring(BasePath.Length);
				}
				else
				{
					string productAppData = SysPath.Combine(cYo.Common.Runtime.ApplicationInfo.CeCompanyName, cYo.Common.Runtime.ApplicationInfo.CeProductName);
					string relativePath = Path.StartsWith(CommonApplicationDataPath)
						? $"ProgramData\\{Path.Substring(CommonApplicationDataPath.Length)}"
						: Path.Substring(SysPath.GetPathRoot(Path).Length).Replace(productAppData, "");
					return relativePath;
				}
			}
		}

		public BackupFileEntry(string basePath, string path)
		{
			BasePath = basePath;
			Path = path;
		}
	}
}
