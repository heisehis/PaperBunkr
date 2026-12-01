using System.Drawing;

namespace cYo.Common.Drawing
{
	public static class EnumExtensions
	{
		private static ImageRotation FromDegrees(int degrees)
		{
			degrees %= 360;
			if (degrees < 0)
			{
				degrees += 360;
			}
			return (ImageRotation)(degrees / 90);
		}

		public static ImageRotation RotateLeft(this ImageRotation rotate)
		{
			return (ImageRotation)((int)(rotate - 1 + 4) % 4);
		}

		public static ImageRotation Add(this ImageRotation rotate, int degrees)
		{
			return FromDegrees(rotate.ToDegrees() + degrees);
		}

		public static int ToDegrees(this ImageRotation rotation)
		{
			switch (rotation)
			{
			case ImageRotation.Rotate90:
				return 90;
			case ImageRotation.Rotate180:
				return 180;
			case ImageRotation.Rotate270:
				return 270;
			default:
				return 0;
			}
		}
	}
}
