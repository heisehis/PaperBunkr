using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using cYo.Common.ComponentModel;

namespace cYo.Common.Drawing
{
	public static class GraphicsExtensions
	{
		public static IDisposable SaveState(this Graphics graphics)
		{
			if (graphics == null)
			{
				return null;
			}
			GraphicsState gs = graphics.Save();
			return new LeanDisposer(delegate
			{
				graphics.Restore(gs);
			});
		}

		public static IDisposable HighQuality(this Graphics graphics, bool enabled, float scale = 0f, bool forceHQ = false)
		{
			InterpolationMode oim = graphics.InterpolationMode;
			InterpolationMode interpolationMode = ((forceHQ || (enabled && scale < 0.5f)) ? InterpolationMode.HighQualityBicubic : InterpolationMode.Default);
			if (oim == interpolationMode)
			{
				return null;
			}
			graphics.InterpolationMode = interpolationMode;
			return new LeanDisposer(delegate
			{
				graphics.InterpolationMode = oim;
			});
		}

		public static IDisposable HighQuality(this Graphics graphics, bool enabled, SizeF dest, SizeF src, bool forceHQ = false)
		{
			dest = graphics.TransformRectangle(CoordinateSpace.Device, CoordinateSpace.World, dest.ToRectangle()).Size;
			return graphics.HighQuality(enabled, src.GetScale(dest), forceHQ);
		}

		public static IDisposable Fast(this Graphics graphics, bool ultraFast = false)
		{
			IDisposable result = graphics.SaveState();
			if (ultraFast)
			{
				graphics.CompositingMode = CompositingMode.SourceOver;
				graphics.CompositingQuality = CompositingQuality.HighSpeed;
				graphics.SmoothingMode = SmoothingMode.None;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
			}
			else
			{
				graphics.CompositingMode = CompositingMode.SourceOver;
				graphics.CompositingQuality = CompositingQuality.HighSpeed;
				graphics.SmoothingMode = SmoothingMode.HighSpeed;
				graphics.PixelOffsetMode = PixelOffsetMode.HighSpeed;
				graphics.InterpolationMode = InterpolationMode.Low;
			}
			return result;
		}

		public static RectangleF TransformRectangle(this Graphics graphics, CoordinateSpace destSpace, CoordinateSpace srcSpace, RectangleF rect)
		{
			PointF[] array = rect.ToPoints();
			graphics.TransformPoints(destSpace, srcSpace, array);
			return array.ToRectangle();
		}

	}
}
