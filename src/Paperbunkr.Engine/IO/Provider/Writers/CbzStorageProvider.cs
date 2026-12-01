using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Writers
{
    [FileFormat("eComic (ZIP)", KnownFileFormats.CBZ, ".cbz")]
    public class CbzStorageProvider : PackedStorageProvider
    {
        private const bool Zip64 = false;

        private Stream file;

        private ZipOutputStream zos;

        protected override void OnCreateFile(string target, StorageSetting setting)
        {
            file = File.Create(target, 100000);
            zos = new ZipOutputStream(file);
            zos.UseZip64 = UseZip64.Off;
            zos.SetLevel(setting.ComicCompression switch
            {
                ExportCompression.Medium => 5,
                ExportCompression.Strong => 9,
                _ => 0
            });
        }

        protected override void OnCloseFile()
        {
            zos.Close();
            file.Close();
        }

        protected override void AddEntry(string name, byte[] data)
        {
            var now = DateTime.Now;
            var entry = new ZipEntry(name)
            {
                Size = data.Length,
                DateTime = now,
            };
            if (!EngineConfiguration.Default.UseLegacyZipConfiguration)
            {
                entry.CompressionMethod = zos.GetLevel() == 0 ? CompressionMethod.Stored : CompressionMethod.Deflated;
                entry.ExtraData = MakeNtfsExtraField(now);
            }

            zos.PutNextEntry(entry);
            zos.Write(data, 0, data.Length);
            zos.CloseEntry();
        }

        private static byte[] MakeNtfsExtraField(DateTime dt)
        {
            long fileTime = dt.ToUniversalTime().ToFileTime();
            byte[] timeBytes = BitConverter.GetBytes(fileTime);

            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);
            bw.Write((ushort)0x000A);
            bw.Write((ushort)32);
            bw.Write((uint)0);
            bw.Write((ushort)0x0001);
            bw.Write((ushort)24);
            bw.Write(timeBytes);
            bw.Write((ulong)0);
            bw.Write((ulong)0);
            return ms.ToArray();
        }
    }
}
