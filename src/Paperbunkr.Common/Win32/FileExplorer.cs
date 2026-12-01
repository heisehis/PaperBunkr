using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace cYo.Common.Win32
{
	public static class FileExplorer
	{
		static class NativeMethods
	{

		[DllImport("shell32.dll")]
		public static extern void ILFree(IntPtr pidlList);

		[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
		public static extern IntPtr ILCreateFromPath(string pszPath);

		[DllImport("shell32.dll")]
		public static extern uint SHOpenFolderAndSelectItems(IntPtr pidlList, uint cild, IntPtr children, uint dwFlags);

		public enum HRESULT : uint
		{
			S_OK = 0,
			S_FALSE = 1,
			E_ABORT = 0x80004004,
			E_ACCESSDENIED = 0x80070005,
			E_FAIL = 0x80004005,
			E_HANDLE = 0x80070006,
			E_INVALIDARG = 0x80070057,
			E_NOTIMPL = 0x80004001,
			E_NOINTERFACE = 0x80004002,
			E_OUTOFMEMORY = 0x8007000E,
			E_POINTER = 0x80004003,
			E_UNEXPECTED = 0x8000FFFF
		}
	}

		public static bool OpenFolderAndSelect(string path, bool useAPI = true)
		{
			if (useAPI)
				return SelectUsingAPI(path);
			else
				return SelectUsingExplorer(path);
		}

		public static bool OpenFolder(string folderPath, bool useAPI = true)
		{
			if (useAPI)
				return OpenFolderUsingAPI(folderPath);
			else
				return OpenFolderUsingExplorer(folderPath);
		}

		private static bool SelectUsingAPI(string path)
		{
			if (string.IsNullOrEmpty(path))
				return false;

			string fullPath = Path.GetFullPath(path);
			bool exists = File.Exists(fullPath) || Directory.Exists(fullPath);
			if (!exists)
				return false;

			IntPtr pidlList = NativeMethods.ILCreateFromPath(fullPath);
			if (pidlList != IntPtr.Zero)
			{
				try
				{
					uint result = NativeMethods.SHOpenFolderAndSelectItems(pidlList, 0, IntPtr.Zero, 0);
					return (NativeMethods.HRESULT)result == NativeMethods.HRESULT.S_OK;
				}
				catch (Exception)
				{
					return false;
				}
				finally
				{
					NativeMethods.ILFree(pidlList);
				}
			}

			return false;
		}

		private static bool SelectUsingExplorer(string path)
		{
			if (string.IsNullOrEmpty(path))
				return false;

			string fullPath = Path.GetFullPath(path);
			bool exists = File.Exists(fullPath) || Directory.Exists(fullPath);
			if (!exists)
				return false;

			try
			{
				Process.Start("explorer.exe", $"/n,/select,\"{fullPath}\"");
				return true;
			}
			catch (Exception)
			{
			}
			return false;
		}

		private static bool OpenFolderUsingExplorer(string folderPath)
		{
			if (string.IsNullOrEmpty(folderPath))
				return false;

			folderPath = Path.GetFullPath(folderPath);
			if (!Directory.Exists(folderPath))
				return false;

			try
			{
				Process.Start("explorer.exe", $"\"{folderPath}\"");
				return true;
			}
			catch (Exception)
			{
			}
			return false;
		}

		private static bool OpenFolderUsingAPI(string folderPath)
		{
			if (string.IsNullOrEmpty(folderPath))
				return false;

			folderPath = Path.GetFullPath(folderPath);
			if (!Directory.Exists(folderPath))
				return false;

			try
			{
				Process.Start(new ProcessStartInfo()
				{
					FileName = folderPath,
					UseShellExecute = true,
					Verb = "open"
				});
				return true;
			}
			catch (Exception)
			{
			}
			return false;
		}
	}
}
