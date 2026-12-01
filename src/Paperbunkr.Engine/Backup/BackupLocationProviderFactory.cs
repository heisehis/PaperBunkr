using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using cYo.Common.Runtime;

namespace cYo.Projects.ComicRack.Engine.Backup
{
	internal class BackupLocationProviderFactory
	{
		private readonly BackupLocationProviderRegistry registry;

		public BackupLocationProviderFactory(
			SystemPaths systemPaths,
			string configFile,
			string defaultListsFile,
			string defaultIconPackagesPath)
		{
			registry = new BackupLocationProviderRegistry();
			InitializeStrategies(systemPaths, configFile, defaultListsFile, defaultIconPackagesPath);
		}

		public IBackupLocationProvider Create(ISupportedBackupOption backupOption, bool includeAllConfigs)
		{
			return registry.Create(backupOption, includeAllConfigs);
		}

		private void InitializeStrategies(
			SystemPaths systemPaths,
			string configFile,
			string defaultListsFile,
			string defaultIconPackagesPath)
		{
			registry.Register(new DatabaseBackupStrategy(systemPaths));

			registry.Register(new ConfigBackupStrategy(configFile, systemPaths));

			registry.Register(new ComicRackIniBackupStrategy(systemPaths));

			registry.Register(new DefaultListsBackupStrategy(defaultListsFile, systemPaths));

			registry.Register(new ScriptsBackupStrategy(systemPaths));

			registry.Register(new ResourcesBackupStrategy(defaultIconPackagesPath, systemPaths));

			registry.Register(new CustomThumbnailsBackupStrategy(systemPaths));

			registry.Register(new CacheBackupStrategy(systemPaths));
		}
	}
}
