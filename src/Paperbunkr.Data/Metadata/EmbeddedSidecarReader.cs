using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Paperbunkr.Data.CeMigration;

namespace Paperbunkr.Data.Metadata;

public static class EmbeddedSidecarReader
{
    public const string FileName = "paperbunkr.json";

    private const int MaxBytes = 1024 * 1024;

    public static PaperbunkrSidecar? TryRead(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                string file = Path.Combine(path, FileName);
                if (!File.Exists(file))
                {
                    return null;
                }

                using var source = File.OpenRead(file);
                return Parse(source);
            }

            string extension = Path.GetExtension(path);
            if (!extension.Equals(".cbz", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            using var zip = ZipFile.OpenRead(path);
            var entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, FileName, StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return null;
            }

            using var stream = entry.Open();
            return Parse(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    private static PaperbunkrSidecar? Parse(Stream stream)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes)
            {
                return null;
            }
        }

        return PaperbunkrSidecar.TryParse(buffer.ToArray());
    }
}
