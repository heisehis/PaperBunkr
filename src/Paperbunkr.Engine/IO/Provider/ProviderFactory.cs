using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using cYo.Common.Collections;
using cYo.Common.Localize;
using cYo.Common.Reflection;
using cYo.Common.Threading;

namespace cYo.Projects.ComicRack.Engine.IO.Provider
{
    public class ProviderFactory<T> : ProviderFactoryBase<T> where T : class
	{
		public void RegisterProvider(Type pt, IEnumerable<FileFormat> formats, bool withLocking = true)
		{
			using (withLocking ? rwLock.UpgradeableReadLock() : null)
			{
				if (!providerDict.Any((IProviderInfo pi) => pi.ProviderType == pt))
				{
					using (withLocking ? rwLock.WriteLock() : null)
					{
						providerDict.Add(new ProviderInfo(pt, formats));
					}
				}
			}
		}

		public override void RegisterProvider(Type pt, bool withLocking = true)
		{
			IValidateProvider validateProvider = Activator.CreateInstance(pt) as IValidateProvider;
			if (validateProvider == null || validateProvider.IsValid)
			{
				RegisterProvider(pt, from ffa in pt.GetAttributes<FileFormatAttribute>()
					select ffa.Format, withLocking);
			}
		}

		public IEnumerable<ProviderInfo> GetProviderInfos()
		{
			return base.GetProviderInfos<ProviderInfo>();
		}

		public IEnumerable<ProviderInfo> GetSourceProviderInfos(string source)
		{
			return from pi in GetProviderInfos()
				   where pi.Formats.Any((FileFormat f) => f.Supports(source))
				   select pi;
		}

		public IEnumerable<Type> GetSourceProviderTypes(string source)
		{
			return from f in GetSourceProviderInfos(source)
				   select f.ProviderType;
		}

		public ProviderInfo GetSourceProviderInfo(string source)
		{
			return GetSourceProviderInfos(source).FirstOrDefault();
		}

		public Type GetSourceProviderType(string source)
		{
			return GetSourceProviderTypes(source).FirstOrDefault();
		}

		public IEnumerable<FileFormat> GetSourceFormats()
		{
			return GetProviderInfos().SelectMany((ProviderInfo pi) => pi.Formats);
		}

		public IEnumerable<FileFormat> GetSourceFormats(string source)
		{
			return GetSourceProviderInfos(source).SelectMany((ProviderInfo pi) => pi.Formats);
		}

		protected virtual FileFormat GetActualSourceFormat(string source)
        {
            return GetSourceFormat(source);
        }

        public FileFormat GetSourceFormat(string source, bool actualFormat = false)
		{
			if(actualFormat)
				return GetActualSourceFormat(source);

			return GetSourceFormats(source).FirstOrDefault((FileFormat ff) => ff.Supports(source));
		}

		public string GetSourceFormatName(string source, bool actualFormat = false)
		{
			FileFormat sourceFormat = GetSourceFormat(source, actualFormat);
			if (sourceFormat != null && !string.IsNullOrEmpty(sourceFormat.Name))
			{
				return sourceFormat.Name;
			}
			return TR.Default["Unknown", "Unknown"];
		}

		public IEnumerable<string> GetFileExtensions()
		{
			return GetSourceFormats().SelectMany((FileFormat f) => f.Extensions).Distinct();
		}

		public IEnumerable<T> CreateProviders()
		{
			return base.CreateProviders<ProviderInfo>();
		}

		public virtual T CreateSourceProvider(string source)
		{
			try
			{
				return Activator.CreateInstance(GetSourceProviderType(source)) as T;
			}
			catch
			{
				return null;
			}
		}
	}
}
