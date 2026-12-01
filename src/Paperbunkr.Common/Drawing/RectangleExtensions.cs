using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace cYo.Common.Drawing
{
	public static class RectangleExtensions
	{
		public static Rectangle Create(Point firstCorner, Point secondCorner)
		{
			int left = Math.Min(firstCorner.X, secondCorner.X);
			int top = Math.Min(firstCorner.Y, secondCorner.Y);
			int right = Math.Max(firstCorner.X, secondCorner.X);
			int bottom = Math.Max(firstCorner.Y, secondCorner.Y);
			return Rectangle.FromLTRB(left, top, right, bottom);
		}

		public static Rectangle Create(Point center, int radiusX, int radiusY)
		{
			int left = center.X - radiusX;
			int top = center.Y - radiusY;
			int right = center.X + radiusX;
			int bottom = center.Y + radiusY;
			return Rectangle.FromLTRB(left, top, right, bottom);
		}

		public static RectangleF Create(PointF firstCorner, PointF secondCorner)
		{
			float left = Math.Min(firstCorner.X, secondCorner.X);
			float top = Math.Min(firstCorner.Y, secondCorner.Y);
			float right = Math.Max(firstCorner.X, secondCorner.X);
			float bottom = Math.Max(firstCorner.Y, secondCorner.Y);
			return RectangleF.FromLTRB(left, top, right, bottom);
		}

		public static bool IsEmpty(this Rectangle rc)
		{
			if (rc.Width != 0)
			{
				return rc.Height == 0;
			}
			return true;
		}

		public static PointF TopLeft(this RectangleF rect)
		{
			return rect.Location;
		}

		public static PointF TopRight(this RectangleF rect)
		{
			return new PointF(rect.Right, rect.Top);
		}

		public static PointF BottomLeft(this RectangleF rect)
		{
			return new PointF(rect.Left, rect.Bottom);
		}

		public static PointF BottomRight(this RectangleF rect)
		{
			return new PointF(rect.Right, rect.Bottom);
		}

		public static Point TopLeft(this Rectangle rect)
		{
			return rect.Location;
		}

		public static Point TopRight(this Rectangle rect)
		{
			return new Point(rect.Right, rect.Top);
		}

		public static Point BottomLeft(this Rectangle rect)
		{
			return new Point(rect.Left, rect.Bottom);
		}

		public static Point BottomRight(this Rectangle rect)
		{
			return new Point(rect.Right, rect.Bottom);
		}

		public static Rectangle Pad(this Rectangle rc, Padding margin)
		{
			rc.X += margin.Left;
			rc.Y += margin.Top;
			rc.Width -= margin.Horizontal;
			rc.Height -= margin.Vertical;
			return rc;
		}

		public static Rectangle Pad(this Rectangle rc, int all)
		{
			return rc.Pad(new Padding(all));
		}

		public static RectangleF Pad(this RectangleF rc, Padding margin)
		{
			rc.X += margin.Left;
			rc.Y += margin.Top;
			rc.Width -= margin.Horizontal;
			rc.Height -= margin.Vertical;
			return rc;
		}

		public static RectangleF Pad(this RectangleF rc, int all)
		{
			return rc.Pad(new Padding(all));
		}

		public static Rectangle Pad(this Rectangle rc, int left, int top, int right = 0, int bottom = 0)
		{
			return rc.Pad(new Padding(left, top, right, bottom));
		}

		public static Rectangle Align(this Rectangle rectangle, Rectangle bounds, ContentAlignment alignment)
		{
			switch (alignment)
			{
			case ContentAlignment.TopLeft:
			case ContentAlignment.TopCenter:
			case ContentAlignment.TopRight:
				rectangle.Y = bounds.Y;
				break;
			case ContentAlignment.MiddleLeft:
			case ContentAlignment.MiddleCenter:
			case ContentAlignment.MiddleRight:
				rectangle.Y = bounds.Y + (bounds.Height - rectangle.Height) / 2;
				break;
			case ContentAlignment.BottomLeft:
			case ContentAlignment.BottomCenter:
			case ContentAlignment.BottomRight:
				rectangle.Y = bounds.Y + bounds.Height - rectangle.Height;
				break;
			}
			switch (alignment)
			{
			case ContentAlignment.TopLeft:
			case ContentAlignment.MiddleLeft:
			case ContentAlignment.BottomLeft:
				rectangle.X = bounds.X;
				break;
			case ContentAlignment.TopCenter:
			case ContentAlignment.MiddleCenter:
			case ContentAlignment.BottomCenter:
				rectangle.X = bounds.X + (bounds.Width - rectangle.Width) / 2;
				break;
			case ContentAlignment.TopRight:
			case ContentAlignment.MiddleRight:
			case ContentAlignment.BottomRight:
				rectangle.X = bounds.X + bounds.Width - rectangle.Width;
				break;
			}
			return rectangle;
		}

		public static Rectangle Center(this Rectangle rectangle, Rectangle bounds)
		{
			return rectangle.Align(bounds, ContentAlignment.MiddleCenter);
		}

		public static RectangleF Align(this RectangleF rectangle, RectangleF bounds, ContentAlignment alignment)
		{
			switch (alignment)
			{
			case ContentAlignment.TopLeft:
			case ContentAlignment.TopCenter:
			case ContentAlignment.TopRight:
				rectangle.Y = bounds.Y;
				break;
			case ContentAlignment.MiddleLeft:
			case ContentAlignment.MiddleCenter:
			case ContentAlignment.MiddleRight:
				rectangle.Y = bounds.Y + (bounds.Height - rectangle.Height) / 2f;
				break;
			case ContentAlignment.BottomLeft:
			case ContentAlignment.BottomCenter:
			case ContentAlignment.BottomRight:
				rectangle.Y = bounds.Y + bounds.Height - rectangle.Height;
				break;
			}
			switch (alignment)
			{
			case ContentAlignment.TopLeft:
			case ContentAlignment.MiddleLeft:
			case ContentAlignment.BottomLeft:
				rectangle.X = bounds.X;
				break;
			case ContentAlignment.TopCenter:
			case ContentAlignment.MiddleCenter:
			case ContentAlignment.BottomCenter:
				rectangle.X = bounds.X + (bounds.Width - rectangle.Width) / 2f;
				break;
			case ContentAlignment.TopRight:
			case ContentAlignment.MiddleRight:
			case ContentAlignment.BottomRight:
				rectangle.X = bounds.X + bounds.Width - rectangle.Width;
				break;
			}
			return rectangle;
		}

		public static RectangleF Center(this RectangleF rectangle, RectangleF bounds)
		{
			return rectangle.Align(bounds, ContentAlignment.MiddleCenter);
		}

		public static Rectangle Scale(this Rectangle rect, float scaleX, float scaleY)
		{
			rect.X = (int)((float)rect.X * scaleX);
			rect.Y = (int)((float)rect.Y * scaleY);
			rect.Width = (int)((float)rect.Width * scaleX);
			rect.Height = (int)((float)rect.Height * scaleY);
			return rect;
		}

		public static Rectangle Scale(this Rectangle rect, float scale)
		{
			return rect.Scale(scale, scale);
		}

		public static Rectangle Fit(this Rectangle rect, Rectangle fit, ScaleMode scaleMode = ScaleMode.FitAll)
		{
			return rect.Scale(rect.Size.GetScale(fit.Size, scaleMode)).Align(fit, ContentAlignment.MiddleCenter);
		}

		public static RectangleF Scale(this RectangleF rect, float scaleX, float scaleY)
		{
			rect.X *= scaleX;
			rect.Y *= scaleY;
			rect.Width *= scaleX;
			rect.Height *= scaleY;
			return rect;
		}

		public static RectangleF Scale(this RectangleF rect, float scale)
		{
			return rect.Scale(scale, scale);
		}

		public static RectangleF Fit(this RectangleF rect, RectangleF fit, ScaleMode scaleMode = ScaleMode.FitAll)
		{
			return rect.Scale(rect.Size.GetScale(fit.Size, scaleMode)).Align(fit, ContentAlignment.MiddleCenter);
		}

		public static Rectangle Round(this RectangleF rect)
		{
			return Rectangle.Round(rect);
		}

		public static RectangleF Add(this RectangleF r, float x, float y)
		{
			r.Offset(x, y);
			return r;
		}

		public static Rectangle Add(this Rectangle r, int x, int y)
		{
			r.Offset(x, y);
			return r;
		}

		public static Rectangle Rotate(this Rectangle rectangle, Matrix rotationMatrix)
		{
			if (rotationMatrix == null)
			{
				throw new ArgumentNullException();
			}
			Point[] array = new Point[4]
			{
				new Point(rectangle.X, rectangle.Y),
				new Point(rectangle.Right, rectangle.Y),
				new Point(rectangle.Right, rectangle.Bottom),
				new Point(rectangle.X, rectangle.Bottom)
			};
			rotationMatrix.TransformPoints(array);
			return array.GetBounds();
		}

		public static Rectangle Rotate(this Rectangle rectangle, int angle)
		{
			return rectangle.Rotate(MatrixUtility.GetRotationMatrix(rectangle.Size, angle));
		}

		public static Rectangle Rotate(this Rectangle rectangle, ImageRotation rotation)
		{
			return rectangle.Rotate(rotation.ToDegrees());
		}

		public static PointF[] ToPoints(this RectangleF rect)
		{
			return new PointF[4]
			{
				rect.TopLeft(),
				rect.TopRight(),
				rect.BottomLeft(),
				rect.BottomRight()
			};
		}

		public static RectangleF ToRectangle(this IEnumerable<PointF> points)
		{
			return RectangleF.FromLTRB(points.Min((PointF pt) => pt.X), points.Min((PointF pt) => pt.Y), points.Max((PointF pt) => pt.X), points.Max((PointF pt) => pt.Y));
		}

		public static Rectangle Subtract(this Rectangle a, Rectangle b)
		{
			Rectangle rectangle = Rectangle.Intersect(a, b);
			if (rectangle.IsEmpty)
			{
				return a;
			}
			if (rectangle.Top == a.Top)
			{
				a = a.Pad(0, rectangle.Height);
			}
			else if (rectangle.Bottom == a.Bottom)
			{
				a = a.Pad(0, 0, 0, rectangle.Height);
			}
			if (rectangle.Left == a.Left)
			{
				a = a.Pad(rectangle.Width, 0);
			}
			else if (rectangle.Right == a.Right)
			{
				a = a.Pad(0, 0, rectangle.Width);
			}
			return a;
		}
	}
}
