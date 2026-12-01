using System;
using System.IO;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books.Mobi
{
	internal static class PalmDocDecompressor
	{
		public static byte[] Decompress(byte[] compressed)
		{
			using var output = new MemoryStream(compressed.Length * 2);
			int i = 0;
			while (i < compressed.Length)
			{
				byte b = compressed[i];

				if (b == 0x00 || (b >= 0x09 && b <= 0x7F))
				{
					output.WriteByte(b);
					i++;
				}
				else if (b >= 0x01 && b <= 0x08)
				{
					int count = b;
					i++;
					for (int n = 0; n < count && i < compressed.Length; n++, i++)
					{
						output.WriteByte(compressed[i]);
					}
				}
				else if (b >= 0x80 && b <= 0xBF)
				{
					if (i + 1 >= compressed.Length)
					{
						throw new InvalidDataException("PalmDOC-compressed record ends mid back-reference.");
					}

					int combined = ((b & 0x3F) << 8) | compressed[i + 1];
					int distance = combined >> 3;
					int length = (combined & 0x07) + 3;
					i += 2;

					long copyStart = output.Length - distance;
					if (copyStart < 0)
					{
						throw new InvalidDataException($"PalmDOC back-reference distance {distance} exceeds decompressed-so-far length {output.Length}.");
					}

					for (int n = 0; n < length; n++)
					{
						output.WriteByte(output.GetBuffer()[copyStart + n]);
					}
				}
				else
				{
					output.WriteByte((byte)' ');
					output.WriteByte((byte)(b ^ 0x80));
					i++;
				}
			}

			return output.ToArray();
		}
	}
}
