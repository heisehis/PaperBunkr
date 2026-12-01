using System;
using System.Collections.Generic;
using System.Drawing;
using cYo.Common.Mathematics;

namespace cYo.Common.Drawing
{
	public static class ColorExtensions
	{
		public static int ToRgb(this Color color)
		{
			return color.ToArgb() & 0xFFFFFF;
		}

		public static bool IsBlackOrWhite(this Color color)
		{
			int num = color.ToRgb();
			if (num != Color.White.ToRgb())
			{
				return num == Color.Black.ToRgb();
			}
			return true;
		}

		public static Color Transparent(this Color color, int alpha)
		{
			return Color.FromArgb(alpha, color);
		}

		public static Color Brightness(this Color color, float f)
		{
			int red = ((int)((float)(int)color.R * f)).Clamp(0, 255);
			int green = ((int)((float)(int)color.G * f)).Clamp(0, 255);
			int blue = ((int)((float)(int)color.B * f)).Clamp(0, 255);
			return Color.FromArgb(red, green, blue);
		}
	}
}
