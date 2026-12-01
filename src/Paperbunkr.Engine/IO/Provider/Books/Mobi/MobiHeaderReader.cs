#nullable enable annotations
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Books.Mobi
{
	internal sealed class MobiHeaderReader
	{
		private const int CompressionTypeOffset = 0;
		private const int TextLengthOffset = 4;
		private const int TextRecordCountOffset = 8;
		private const int TextRecordSizeOffset = 10;
		private const int EncryptionTypeOffset = 12;

		private const int MobiHeaderStart = 16;
		private const int MobiIdentifierOffset = 16;
		private const int MobiHeaderLengthOffset = 20;
		private const int TextEncodingOffset = 28;
		private const int FullNameOffsetOffset = 84;
		private const int FullNameLengthOffset = 88;
		private const int FirstImageIndexOffset = 108;
		private const int ExthFlagsOffset = 128;
		private const uint ExthPresentFlag = 0x40;

		public int CompressionType { get; }

		public int EncryptionType { get; }

		public int TextRecordCount { get; }

		public int TextRecordSize { get; }

		public int TextEncodingCodePage { get; } = 65001;

		public string? Title { get; }

		public string? Author { get; }

		public int? CoverRecordIndex { get; }

		public int? FirstImageRecordIndex { get; }

		public int? Kf8BoundaryRecordIndex { get; }

		public string? Publisher { get; }

		public string? Description { get; }

		public string? Isbn { get; }

		public string? Language { get; }

		public IReadOnlyList<string> Subjects { get; }

		public MobiHeaderReader(byte[] record0)
		{
			if (record0.Length < 16)
			{
				throw new InvalidDataException("MOBI record 0 is too short to contain a PalmDOC header.");
			}

			CompressionType = PalmDbReader.ReadUInt16BE(record0, CompressionTypeOffset);
			TextRecordCount = PalmDbReader.ReadUInt16BE(record0, TextRecordCountOffset);
			TextRecordSize = PalmDbReader.ReadUInt16BE(record0, TextRecordSizeOffset);
			EncryptionType = PalmDbReader.ReadUInt16BE(record0, EncryptionTypeOffset);

			string? title = null;
			string? author = null;
			int? coverIndex = null;
			int? kf8Boundary = null;
			string? publisher = null;
			string? description = null;
			string? isbn = null;
			string? language = null;
			var subjects = new List<string>();

			bool hasMobiHeader = record0.Length >= MobiIdentifierOffset + 4
				&& Encoding.ASCII.GetString(record0, MobiIdentifierOffset, 4) == "MOBI";

			if (hasMobiHeader)
			{
				int headerLength = (int)PalmDbReader.ReadUInt32BE(record0, MobiHeaderLengthOffset);

				if (record0.Length >= TextEncodingOffset + 4)
				{
					int codePage = (int)PalmDbReader.ReadUInt32BE(record0, TextEncodingOffset);
					if (codePage == 65001 || codePage == 1252)
					{
						TextEncodingCodePage = codePage;
					}
				}

				if (record0.Length >= FullNameLengthOffset + 4)
				{
					int fullNameOffset = (int)PalmDbReader.ReadUInt32BE(record0, FullNameOffsetOffset);
					int fullNameLength = (int)PalmDbReader.ReadUInt32BE(record0, FullNameLengthOffset);
					if (fullNameOffset > 0 && fullNameLength > 0 && fullNameOffset + fullNameLength <= record0.Length)
					{
						title = Encoding.UTF8.GetString(record0, fullNameOffset, fullNameLength);
					}
				}

				int firstImageIndex = -1;
				if (record0.Length >= FirstImageIndexOffset + 4)
				{
					firstImageIndex = (int)PalmDbReader.ReadUInt32BE(record0, FirstImageIndexOffset);
				}

				bool hasExth = record0.Length >= ExthFlagsOffset + 4
					&& (PalmDbReader.ReadUInt32BE(record0, ExthFlagsOffset) & ExthPresentFlag) != 0;

				if (hasExth)
				{
					int exthStart = MobiHeaderStart + headerLength;
					if (exthStart + 12 <= record0.Length && Encoding.ASCII.GetString(record0, exthStart, 4) == "EXTH")
					{
						int exthRecordCount = (int)PalmDbReader.ReadUInt32BE(record0, exthStart + 8);
						int pos = exthStart + 12;
						for (int i = 0; i < exthRecordCount && pos + 8 <= record0.Length; i++)
						{
							int type = (int)PalmDbReader.ReadUInt32BE(record0, pos);
							int recordLength = (int)PalmDbReader.ReadUInt32BE(record0, pos + 4);
							int dataLength = recordLength - 8;
							if (dataLength < 0 || pos + recordLength > record0.Length)
							{
								break;
							}

							switch (type)
							{
								case 100:
									string a = Encoding.UTF8.GetString(record0, pos + 8, dataLength);
									author = author is null ? a : $"{author}; {a}";
									break;

								case 101:
									publisher = Encoding.UTF8.GetString(record0, pos + 8, dataLength).Trim();
									break;

								case 103:
									description = Encoding.UTF8.GetString(record0, pos + 8, dataLength).Trim();
									break;

								case 104:
									isbn = Encoding.UTF8.GetString(record0, pos + 8, dataLength).Trim();
									break;

								case 105:
									subjects.Add(Encoding.UTF8.GetString(record0, pos + 8, dataLength).Trim());
									break;

								case 524:
									language = Encoding.UTF8.GetString(record0, pos + 8, dataLength).Trim();
									break;

								case 503:
									title = Encoding.UTF8.GetString(record0, pos + 8, dataLength);
									break;

								case 201 when dataLength == 4:
									coverIndex = (int)PalmDbReader.ReadUInt32BE(record0, pos + 8);
									break;

								case 121 when dataLength == 4:
									kf8Boundary = (int)PalmDbReader.ReadUInt32BE(record0, pos + 8);
									break;
							}

							pos += recordLength;
						}
					}
				}

				CoverRecordIndex = coverIndex.HasValue && firstImageIndex >= 0 ? firstImageIndex + coverIndex.Value : null;
				FirstImageRecordIndex = firstImageIndex > 0 ? firstImageIndex : null;
			}

			Title = title;
			Author = author;
			Kf8BoundaryRecordIndex = kf8Boundary;
			Publisher = string.IsNullOrWhiteSpace(publisher) ? null : publisher;
			Description = string.IsNullOrWhiteSpace(description) ? null : description;
			Isbn = string.IsNullOrWhiteSpace(isbn) ? null : isbn;
			Language = string.IsNullOrWhiteSpace(language) ? null : language;
			Subjects = subjects.Where(s => s.Length > 0).ToList();
		}
	}
}
