using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using cYo.Common.Runtime;

namespace cYo.Projects.ComicRack.Engine.Backup
{
	internal interface IBackupLocationProviderStrategy
	{
		ISupportedBackupOption SupportedBackupOption { get; }
		IBackupLocationProvider CreateProvider(bool includeAllConfigs);
	}

	internal interface ISupportedBackupOption
	{
		BackupOptions BackupOption { get; }
	}

	internal record SupportedBackupOption(BackupOptions BackupOption) : ISupportedBackupOption;

	internal class BackupLocationProviderRegistry
	{
		private readonly Dictionary<ISupportedBackupOption, IBackupLocationProviderStrategy> strategies =
			new Dictionary<ISupportedBackupOption, IBackupLocationProviderStrategy>();

		public void Register(IBackupLocationProviderStrategy strategy)
		{
			if (strategy == null)
				throw new ArgumentNullException(nameof(strategy));

			strategies[strategy.SupportedBackupOption] = strategy;
		}

		public IBackupLocationProvider Create(ISupportedBackupOption backupOption, bool includeAllConfigs)
		{
			if (strategies.TryGetValue(backupOption, out var strategy))
				return strategy.CreateProvider(includeAllConfigs);

			throw new ArgumentException(
				$"Unsupported backup option: {backupOption}. No strategy registered.",
				nameof(backupOption));
		}
	}

	#region Concrete Backup Strategy Implementations

	internal abstract class BackupLocationProviderStrategy : IBackupLocationProviderStrategy
	{
		protected readonly SystemPaths systemPaths;

		public abstract ISupportedBackupOption SupportedBackupOption { get; }
		public abstract IBackupLocationProvider CreateProvider(bool includeAllConfigs);

		protected BackupLocationProviderStrategy(SystemPaths systemPaths)
		{
			this.systemPaths = systemPaths ?? throw new ArgumentNullException(nameof(systemPaths));
		}

		protected IBackupLocationProvider GetBackupLocationProvider(IEnumerable<string> pathProvider, bool isFile, string baseFolder, bool includeAllConfigs)
		{
			if (includeAllConfigs)
				return new FullBackupLocationProvider(pathProvider, isFile, baseFolder, systemPaths);
			else
				return new BackupLocationProvider(pathProvider, isFile, baseFolder);
		}
	}

	internal class DatabaseBackupStrategy : BackupLocationProviderStrategy
	{
		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.Database);

		public DatabaseBackupStrategy(SystemPaths systemPaths) : base(systemPaths)
		{
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				[$"{systemPaths.DatabasePath}.xml", $"{systemPaths.DatabasePath}.xml.bak"],
				isFile: true,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class ConfigBackupStrategy : BackupLocationProviderStrategy
	{
		private readonly string configFile;

		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.Config);

		public ConfigBackupStrategy(string configFile, SystemPaths systemPaths) : base (systemPaths)
		{
			this.configFile = configFile ?? throw new ArgumentNullException(nameof(configFile));
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				[configFile],
				isFile: true,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class ComicRackIniBackupStrategy : BackupLocationProviderStrategy
	{
 		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.ComicRackINI);

		public ComicRackIniBackupStrategy(SystemPaths systemPaths) : base(systemPaths)
		{
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				IniFile.GetUserLocations(GetComicRackIniFileName()),
				isFile: true,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}

		private string GetComicRackIniFileName()
		{
			return Path.GetFileNameWithoutExtension(Assembly.GetEntryAssembly().Location) + ".ini";
		}
	}

	internal class DefaultListsBackupStrategy : BackupLocationProviderStrategy
	{
		private readonly string defaultListsFile;

		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.DefaultLists);

		public DefaultListsBackupStrategy(string defaultListsFile, SystemPaths systemPaths) : base(systemPaths)
		{
			this.defaultListsFile = defaultListsFile ?? throw new ArgumentNullException(nameof(defaultListsFile));
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				IniFile.GetUserLocations(defaultListsFile),
				isFile: true,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class ScriptsBackupStrategy : BackupLocationProviderStrategy
	{
		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.Scripts);

		public ScriptsBackupStrategy(SystemPaths systemPaths) : base(systemPaths)
		{
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				[systemPaths.ScriptPathSecondary],
				isFile: false,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class ResourcesBackupStrategy : BackupLocationProviderStrategy
	{
		private readonly string defaultIconPackagesPath;
		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.Resources);

		public ResourcesBackupStrategy(string defaultIconPackagesPath, SystemPaths systemPaths) : base (systemPaths)
		{
			this.defaultIconPackagesPath = defaultIconPackagesPath ?? throw new ArgumentNullException(nameof(defaultIconPackagesPath));
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				IniFile.GetUserLocations(defaultIconPackagesPath),
				isFile: false,
				systemPaths.ApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class CustomThumbnailsBackupStrategy : BackupLocationProviderStrategy
	{
		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.CustomThumbnails);

		public CustomThumbnailsBackupStrategy(SystemPaths systemPaths) : base(systemPaths)
		{
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				[systemPaths.CustomThumbnailPath],
				isFile: false,
				systemPaths.LocalApplicationDataPath,
				includeAllConfigs);
		}
	}

	internal class CacheBackupStrategy : BackupLocationProviderStrategy
	{
		public override ISupportedBackupOption SupportedBackupOption => new SupportedBackupOption(BackupOptions.Cache);

		public CacheBackupStrategy(SystemPaths systemPaths) : base(systemPaths)
		{
		}

		public override IBackupLocationProvider CreateProvider(bool includeAllConfigs)
		{
			return GetBackupLocationProvider(
				[systemPaths.ImageCachePath, systemPaths.ThumbnailCachePath, systemPaths.FileCachePath],
				isFile: false,
				systemPaths.LocalApplicationDataPath,
				includeAllConfigs);
		}
	}

	#endregion
}
