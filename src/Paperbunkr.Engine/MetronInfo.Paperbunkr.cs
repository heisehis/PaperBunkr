using System.IO;
using cYo.Common.Xml;

namespace cYo.Projects.ComicRack.Engine
{
	public partial class MetronInfo
	{
		[System.Xml.Serialization.XmlElementAttribute("AlternativeNumber")]
		public string AlternativeNumber { get; set; }

		[System.Xml.Serialization.XmlElementAttribute("CommunityRating")]
		public CommunityRatingType CommunityRating { get; set; }

		public byte[] ToArray()
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				XmlUtility.GetSerializer<MetronInfo>().Serialize(memoryStream, this);
				return memoryStream.ToArray();
			}
		}

		public static MetronInfo TryRead(Stream inStream)
		{
			try
			{
				return XmlUtility.GetSerializer<MetronInfo>().Deserialize(inStream) as MetronInfo;
			}
			catch (System.Exception)
			{
				return null;
			}
		}
	}

	[System.SerializableAttribute()]
	[System.Xml.Serialization.XmlTypeAttribute("communityRatingType", Namespace = "")]
	public partial class CommunityRatingType
	{
		[System.Xml.Serialization.XmlElementAttribute("AverageRating")]
		public decimal AverageRating { get; set; }

		[System.Xml.Serialization.XmlElementAttribute("RatingCount")]
		public int RatingCount { get; set; }

		[System.Xml.Serialization.XmlIgnoreAttribute()]
		public bool RatingCountSpecified { get; set; }
	}
}
