using System.IO;

namespace Paperbunkr.App.Services;

public static class CoverImageDimensions
{
    public static bool TryRead(string path, out int width, out int height)
    {
        width = 0;
        height = 0;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream);

            if (reader.ReadByte() != 0xFF || reader.ReadByte() != 0xD8)
            {
                return false;
            }

            while (stream.Position < stream.Length)
            {
                byte marker = reader.ReadByte();
                if (marker != 0xFF)
                {
                    continue;
                }

                byte type = reader.ReadByte();
                while (type == 0xFF && stream.Position < stream.Length)
                {
                    type = reader.ReadByte();
                }

                if (type == 0xD9 || type == 0x01 || (type >= 0xD0 && type <= 0xD7))
                {
                    continue;
                }

                if (stream.Position + 2 > stream.Length)
                {
                    return false;
                }

                int segmentLength = (reader.ReadByte() << 8) | reader.ReadByte();
                if (segmentLength < 2)
                {
                    return false;
                }

                bool isStartOfFrame = type >= 0xC0 && type <= 0xCF && type != 0xC4 && type != 0xC8 && type != 0xCC;
                if (isStartOfFrame)
                {
                    if (stream.Position + 5 > stream.Length)
                    {
                        return false;
                    }

                    reader.ReadByte();
                    height = (reader.ReadByte() << 8) | reader.ReadByte();
                    width = (reader.ReadByte() << 8) | reader.ReadByte();
                    return width > 0 && height > 0;
                }

                stream.Position += segmentLength - 2;
            }

            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (System.Exception)
        {
            return false;
        }
    }
}
