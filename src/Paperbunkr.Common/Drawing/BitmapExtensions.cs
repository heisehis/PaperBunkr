using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using cYo.Common.ComponentModel;
using cYo.Common.Runtime;

namespace cYo.Common.Drawing
{
	public static class BitmapExtensions
	{
		private const float Pi = (float)Math.PI;

		public static Bitmap Resize(this Bitmap bmp, Size size, BitmapResampling resampling = BitmapResampling.BilinearHQ, PixelFormat format = PixelFormat.Format32bppArgb)
		{
			try
			{
				if (bmp == null || size.IsEmpty())
				{
					return null;
				}
				if (bmp.Size.IsEmpty())
				{
					return bmp;
				}
				switch (resampling)
				{
					case BitmapResampling.FastAndUgly:
						return ImageProcessing.ResizeFast(bmp, size.Width, size.Height, format, ResizeFastInterpolation.NearestNeighbor);
					case BitmapResampling.FastBilinear:
						return ImageProcessing.ResizeFast(bmp, size.Width, size.Height, format, ResizeFastInterpolation.Bilinear);
					case BitmapResampling.FastBicubic:
						return ImageProcessing.ResizeFast(bmp, size.Width, size.Height, format, ResizeFastInterpolation.Bicubic);
					case BitmapResampling.BilinearHQ:
						return ImageProcessing.ResizeBiliniearHQ(bmp, size.Width, size.Height, format);
					case BitmapResampling.GdiPlus:
						return ImageProcessing.ResizeGdi(bmp, size.Width, size.Height, format);
					case BitmapResampling.GdiPlusHQ:
						return ImageProcessing.ResizeGdi(bmp, size.Width, size.Height, format, highQuality: true);
					default:
						throw new ArgumentOutOfRangeException("resampling");
				}
			}
			catch
			{
				return null;
			}
		}

		public static Bitmap Resize(this Bitmap bmp, int width, int height)
		{
			return bmp.Resize(new Size(width, height));
		}

		public static Bitmap Scale(this Bitmap bmp, Size size, BitmapResampling resampling = BitmapResampling.BilinearHQ, PixelFormat format = PixelFormat.Format32bppArgb)
		{
			if (bmp == null)
			{
				return null;
			}
			if (bmp.Size.IsEmpty())
			{
				return bmp;
			}
			return bmp.Resize(bmp.Size.ToRectangle(size).Size, resampling, format);
		}

		public static Bitmap Scale(this Bitmap bmp, int width, int height)
		{
			return bmp.Scale(new Size(width, height));
		}

		public static Bitmap Scale(this Bitmap bmp, float factor)
		{
			return bmp.Resize(new Size((int)((float)bmp.Width * factor), (int)((float)bmp.Height * factor)), BitmapResampling.GdiPlus);
		}

		private static ImageCodecInfo GetEncoderInfo(ImageFormat format)
		{
			return ImageCodecInfo.GetImageEncoders().FirstOrDefault((ImageCodecInfo ici) => ici.FormatID == format.Guid);
		}

		public static void SaveJpeg(this Image image, Stream s, int quality = -1)
		{
			image.SaveImage(s, ImageFormat.Jpeg, -1, quality);
		}

		public static void SaveJpeg(this Image image, string file, int quality = -1)
		{
			image.SaveImage(file, ImageFormat.Jpeg, -1, quality);
		}

		public static void SaveImage(this Image image, string file, ImageFormat imageFormat, int colorDepth = -1, int quality = -1)
		{
			using (Stream ms = File.Create(file))
			{
				image.SaveImage(ms, imageFormat, colorDepth, quality);
			}
		}

		public static void SaveImage(this Image image, Stream ms, ImageFormat imageFormat, int colorDepth = -1, int quality = -1)
		{
			int num = 0;
			if (colorDepth > 0)
			{
				num++;
			}
			if (quality > -1)
			{
				num++;
			}
			if (num == 0)
			{
				image.Save(ms, imageFormat);
				return;
			}
			using (EncoderParameters encoderParameters = new EncoderParameters(num))
			{
				ImageCodecInfo encoderInfo = GetEncoderInfo(imageFormat);
				if (quality >= 0)
				{
					encoderParameters.Param[--num] = new EncoderParameter(Encoder.Quality, quality);
				}
				if (colorDepth > 0)
				{
					encoderParameters.Param[--num] = new EncoderParameter(Encoder.ColorDepth, colorDepth);
				}
				image.Save(ms, encoderInfo, encoderParameters);
			}
		}

		public static byte[] ImageToJpegBytes(this Image image, int quality = -1)
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				image.SaveJpeg(memoryStream, quality);
				return memoryStream.ToArray();
			}
		}

		public static byte[] ImageToBytes(this Image image, ImageFormat imageFormat, int colorDepth = -1, int quality = -1)
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				image.SaveImage(memoryStream, imageFormat, colorDepth, quality);
				return memoryStream.ToArray();
			}
		}

		public static Bitmap BitmapFromStream(Stream stream, PixelFormat pixelFormat, bool alwaysCreateCopy)
		{
			Bitmap bitmap = null;
			try
			{
				bitmap = LoadBitmap32BitFix(stream);
				if (pixelFormat == PixelFormat.Undefined)
				{
					pixelFormat = bitmap?.PixelFormat ?? PixelFormat.Format32bppArgb;
				}
				if (alwaysCreateCopy || bitmap == null || bitmap.PixelFormat != pixelFormat)
				{
					return bitmap.CreateCopy(pixelFormat, alwaysTrueCopy: true);
				}
				return bitmap;
			}
			catch
			{
				bitmap?.Dispose();
				throw;
			}
		}

		private static Bitmap LoadBitmap32BitFix(Stream s)
		{
			if (Machine.Is64Bit)
			{
				return Image.FromStream(s, useEmbeddedColorManagement: false, validateImageData: false) as Bitmap;
			}
			try
			{
				Bitmap bitmap = Image.FromStream(s, useEmbeddedColorManagement: false, validateImageData: false) as Bitmap;
				if (bitmap == null)
				{
					return bitmap;
				}
				if (bitmap.Width == 0 || bitmap.Height == 0)
				{
					throw new IOException();
				}
				return bitmap;
			}
			catch (Exception)
			{
				MemoryStream memoryStream = new MemoryStream();
				s.Position = 0L;
				if (!JpegFile.RemoveExif(s, memoryStream))
				{
					return null;
				}
				memoryStream.Position = 0L;
				return Image.FromStream(memoryStream, useEmbeddedColorManagement: false, validateImageData: false) as Bitmap;
			}
		}

		public static Bitmap BitmapFromStream(Stream stream, bool alwaysCreateCopy = false)
		{
			return BitmapFromStream(stream, PixelFormat.Format32bppArgb, alwaysCreateCopy);
		}

		public static Bitmap BitmapFromBytes(byte[] data)
		{
			return BitmapFromStream(new MemoryStream(data));
		}

		public static Bitmap BitmapFromFile(string file, bool alwaysCreateCopy = true)
		{
			using (FileStream stream = File.OpenRead(file))
			{
				return BitmapFromStream(stream, alwaysCreateCopy);
			}
		}

		public static Bitmap Clone(this Bitmap bmp, PixelFormat format, bool alwaysClone = false)
		{
			if (bmp == null || (bmp.PixelFormat == format && !alwaysClone))
			{
				return bmp;
			}
			return bmp.Clone(bmp.Size.ToRectangle(), format);
		}

		public static Bitmap ToOptimized(this Bitmap bmp, bool disposeOriginal = true)
		{
			Bitmap bitmap = bmp.Clone(PixelFormat.Format32bppPArgb);
			if (bmp != bitmap)
			{
				bmp.SafeDispose();
			}
			return bitmap;
		}

		public static Bitmap CreateCopy(this Image image, Rectangle clip, PixelFormat format, bool alwaysTrueCopy = false)
		{
			Bitmap bitmap = null;
			try
			{
				if (image == null)
				{
					return null;
				}
				if (format == PixelFormat.Undefined)
				{
					format = image.PixelFormat;
				}
				Bitmap bitmap2 = image as Bitmap;
				if (bitmap2 != null)
				{
					if (!alwaysTrueCopy && image.Size == clip.Size && image.PixelFormat == format)
					{
						return (Bitmap)bitmap2.Clone();
					}
					if (format == PixelFormat.Format32bppArgb || format == PixelFormat.Format24bppRgb)
					{
						try
						{
							return bitmap2.Copy(clip, format);
						}
						catch
						{
						}
					}
				}
				bitmap = new Bitmap(clip.Width, clip.Height, format);
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.SmoothingMode = SmoothingMode.None;
					graphics.InterpolationMode = InterpolationMode.Low;
					graphics.DrawImage(image, new Rectangle(0, 0, clip.Width, clip.Height), clip, GraphicsUnit.Pixel);
				}
				return bitmap;
			}
			catch
			{
				bitmap?.Dispose();
				return null;
			}
		}

		public static Bitmap CreateCopy(this Image image, Rectangle clip, bool alwaysTrueCopy = false)
		{
			return image.CreateCopy(clip, PixelFormat.Format32bppArgb, alwaysTrueCopy);
		}

		public static Bitmap CreateCopy(this Image image, PixelFormat pixelFormat, bool alwaysTrueCopy = false)
		{
			return image.CreateCopy(new Rectangle(0, 0, image.Width, image.Height), pixelFormat, alwaysTrueCopy);
		}

		public static Bitmap CreateCopy(this Image image, bool alwaysTrueCopy = false)
		{
			return image.CreateCopy(PixelFormat.Format32bppArgb, alwaysTrueCopy);
		}

		public static Bitmap Crop(this Image image, Rectangle clip, bool alwaysTrueCopy = false)
		{
			return image.CreateCopy(clip, image.PixelFormat, alwaysTrueCopy);
		}

		public static Bitmap Rotate(this Bitmap image, ImageRotation rotation)
		{
			if (image == null)
			{
				return null;
			}
			Bitmap bitmap = (Bitmap)image.Clone();
			switch (rotation)
			{
			case ImageRotation.Rotate90:
				bitmap.RotateFlip(RotateFlipType.Rotate90FlipNone);
				break;
			case ImageRotation.Rotate180:
				bitmap.RotateFlip(RotateFlipType.Rotate180FlipNone);
				break;
			case ImageRotation.Rotate270:
				bitmap.RotateFlip(RotateFlipType.Rotate270FlipNone);
				break;
			}
			return bitmap;
		}

        public static Bitmap Merge(Bitmap firstImage, Bitmap secondImage)
        {
			try
			{
				var width = firstImage.Width + secondImage.Width;
				var height = Math.Max(firstImage.Height, secondImage.Height);

				Bitmap result = new Bitmap(width, height);
				using (Graphics g = Graphics.FromImage(result))
				{
					g.DrawImage(firstImage, 0, 0, firstImage.Width, firstImage.Height);
					g.DrawImage(secondImage, firstImage.Width, 0, secondImage.Width, secondImage.Height);
				}

				return result;
			}
			catch
			{
				return null;
			}
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);
    }
}
