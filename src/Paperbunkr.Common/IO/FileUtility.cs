using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using cYo.Common.Win32;

namespace cYo.Common.IO
{
	public static class FileUtility
	{
		[Flags]
		public enum FileFolderAction
		{
			Default = 0x0,
			IgnoreFile = 0x1,
			IgnoreFolder = 0x2,
			IgnoreSubFolders = 0x4
		}

		private static class Native
		{
			public const int GCT_INVALID = 0;

			public const int GCT_LFNCHAR = 1;

			public const int GCT_SHORTCHAR = 2;

			public const int GCT_WILD = 4;

			public const int GCT_SEPARATOR = 8;

			[DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
			public static extern int PathGetCharType(char c);
		}

		private static FileFolderAction SafeValidator(Func<string, bool, FileFolderAction> validator, string path, bool isPath)
		{
			return validator?.Invoke(path, isPath) ?? FileFolderAction.Default;
		}

		public static IEnumerable<string> GetFiles(string path, SearchOption searchOption, Func<string, bool, FileFolderAction> validator = null, params string[] extensions)
		{
			FileFolderAction pathAction = SafeValidator(validator, path, isPath: true);
			if (pathAction.HasFlag(FileFolderAction.IgnoreFolder) || string.IsNullOrEmpty(path))
			{
				yield break;
			}
			foreach (string item in new FileSystemEnumerable(path))
			{
				string checkFile = item;
				FileFolderAction fileFolderAction = SafeValidator(validator, checkFile, isPath: false);
				if (!fileFolderAction.HasFlag(FileFolderAction.IgnoreFile) && (extensions == null || extensions.Length == 0 || extensions.Any((string ext) => checkFile.EndsWith(ext, StringComparison.OrdinalIgnoreCase))))
				{
					yield return item;
				}
			}
			if (searchOption != SearchOption.AllDirectories || pathAction.HasFlag(FileFolderAction.IgnoreSubFolders))
			{
				yield break;
			}
			foreach (string item2 in new FileSystemEnumerable(path, FileSystemEnumeratorType.Folder))
			{
				foreach (string file in GetFiles(item2, searchOption, validator, extensions))
				{
					yield return file;
				}
			}
		}

		public static IEnumerable<string> GetFiles(string path, SearchOption searchOption, params string[] extensions)
		{
			return GetFiles(path, searchOption, null, extensions);
		}

		private static string NetMakeValidFilename(string name, char safe)
		{
			StringBuilder stringBuilder = new StringBuilder(name);
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				stringBuilder.Replace(oldChar, safe);
			}
			return stringBuilder.ToString();
		}

		public static string MakeValidFilename(string name, char safe = '_')
		{
			try
			{
				StringBuilder stringBuilder = new StringBuilder();
				foreach (char c in name)
				{
					int num = Native.PathGetCharType(c);
					if (num == Native.GCT_INVALID || ((uint)num & 0xCu) != 0)
					{
						stringBuilder.Append(safe);
					}
					else
					{
						stringBuilder.Append(c);
					}
				}
				return stringBuilder.ToString();
			}
			catch (Exception)
			{
				return NetMakeValidFilename(name, safe);
			}
		}

		public static bool CreateEmpty(string path)
		{
			try
			{
				using (File.CreateText(path))
				{
				}
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static bool SafeDelete(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return false;
			}
			try
			{
				File.Delete(path);
				return true;
			}
			catch
			{
				return false;
			}
		}

		public static bool SafeDirectoryDelete(string path, bool recursive = true)
		{
			try
			{
				Directory.Delete(path, recursive);
				return true;
			}
			catch
			{
				return false;
			}
		}

		public static IEnumerable<string> ReadLines(this TextReader tr)
		{
			while (true)
			{
				string text;
				string line = (text = tr.ReadLine());
				if (text != null)
				{
					yield return line;
					continue;
				}
				break;
			}
		}
	}
}
