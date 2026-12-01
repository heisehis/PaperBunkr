using System;
using System.ComponentModel;
using System.Xml.Serialization;

namespace cYo.Common.Windows.Forms
{
	[Serializable]
	public class ItemViewColumnInfo
	{
		private bool visible = true;

		private int width = 80;

		private readonly string name = null;

		[NonSerialized]
		private readonly object tag = null;

		private DateTime lastTimeVisible = DateTime.MinValue;

		[XmlAttribute]
		[DefaultValue(0)]
		public int Id { get; set; }

		[XmlAttribute]
		[DefaultValue(0)]
		public int FormatId { get; set; }

		[XmlAttribute]
		[DefaultValue(true)]
		public bool Visible
		{
			get => visible;
			set => visible = value;
		}

		[XmlAttribute]
		[DefaultValue(80)]
		public int Width
		{
			get => width;
			set => width = value;
		}

		public string Name => name;

		public object Tag => tag;

		[DefaultValue(typeof(DateTime), "0001-01-01T00:00:00")]
		public DateTime LastTimeVisible
		{
			get => lastTimeVisible;
			set => lastTimeVisible = value;
		}

		public ItemViewColumnInfo()
		{
		}

		public override string ToString()
		{
			if (!string.IsNullOrEmpty(name))
			{
				return name;
			}
			return string.Empty;
		}
	}
}
