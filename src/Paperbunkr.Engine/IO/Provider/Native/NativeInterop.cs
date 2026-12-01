using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Native
{
	internal static class NativeInterop
	{
		public static string ResolveNativeAssetPath(Assembly assembly, string fileName)
		{
			string baseDir = Path.GetDirectoryName(assembly.Location) ?? AppContext.BaseDirectory;
			string arch = RuntimeInformation.ProcessArchitecture switch
			{
				Architecture.X64 => "x64",
				Architecture.X86 => "x86",
				Architecture.Arm64 => "arm64",
				_ => RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()
			};

			foreach (string candidate in new[]
			{
				Path.Combine(baseDir, arch, fileName),
				Path.Combine(baseDir, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", fileName),
				Path.Combine(baseDir, fileName)
			})
			{
				if (File.Exists(candidate))
				{
					return candidate;
				}
			}

			return fileName;
		}

		public static void RegisterResolver(Assembly assembly, string libraryName)
		{
			NativeLibrary.SetDllImportResolver(assembly, (name, requestingAssembly, searchPath) =>
			{
				if (!string.Equals(name, libraryName, StringComparison.OrdinalIgnoreCase))
				{
					return IntPtr.Zero;
				}

				string fileName = MapLibraryName(libraryName);
				string baseDir = Path.GetDirectoryName(requestingAssembly.Location) ?? AppContext.BaseDirectory;
				string arch = RuntimeInformation.ProcessArchitecture switch
				{
					Architecture.X64 => "x64",
					Architecture.X86 => "x86",
					Architecture.Arm64 => "arm64",
					_ => RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()
				};

				foreach (string candidate in new[]
				{
					Path.Combine(baseDir, arch, fileName),
					Path.Combine(baseDir, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", fileName),
					Path.Combine(baseDir, fileName)
				})
				{
					if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle))
					{
						return handle;
					}
				}

				return NativeLibrary.TryLoad(fileName, assembly, searchPath, out IntPtr fallback) ? fallback : IntPtr.Zero;
			});
		}

		private static string MapLibraryName(string libraryName)
		{
			if (OperatingSystem.IsWindows())
			{
				return libraryName + ".dll";
			}
			if (OperatingSystem.IsMacOS())
			{
				return "lib" + libraryName.TrimStart('l', 'i', 'b') + ".dylib";
			}
			return "lib" + libraryName.TrimStart('l', 'i', 'b') + ".so";
		}
	}
}
