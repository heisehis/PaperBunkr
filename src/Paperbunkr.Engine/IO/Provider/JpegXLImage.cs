using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using cYo.Common.Drawing;
using Native = cYo.Projects.ComicRack.Engine.IO.Provider.Native;

namespace cYo.Projects.ComicRack.Engine.IO.Provider
{
    public static class JpegXLImage
    {
        #region Native Methods

        public static class NativeMethods
        {
            private const string JxlLibrary = "jxl";

            static NativeMethods()
            {
                Native.NativeInterop.RegisterResolver(typeof(NativeMethods).Assembly, JxlLibrary);
            }

            #region Decoder Functions

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr JxlDecoderCreate(IntPtr memoryManager);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern void JxlDecoderDestroy(IntPtr decoder);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderSubscribeEvents(IntPtr decoder, int eventsWanted);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderSetInput(IntPtr decoder, byte[] data, UIntPtr size);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderProcessInput(IntPtr decoder);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderGetBasicInfo(IntPtr decoder, out JxlBasicInfo info);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderImageOutBufferSize(IntPtr decoder, ref JxlPixelFormat format, out UIntPtr size);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlDecoderStatus JxlDecoderSetImageOutBuffer(IntPtr decoder, ref JxlPixelFormat format, IntPtr buffer, UIntPtr size);

            #endregion

            #region Encoder Functions

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr JxlEncoderCreate(IntPtr memoryManager);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern void JxlEncoderDestroy(IntPtr encoder);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern IntPtr JxlEncoderFrameSettingsCreate(IntPtr encoder, IntPtr frameSettingsSource);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderSetFrameDistance(IntPtr frameSettings, float distance);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderSetFrameLossless(IntPtr frameSettings, int lossless);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderFrameSettingsSetOption(IntPtr frameSettings, JxlEncoderFrameSettingId option, long value);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderSetBasicInfo(IntPtr encoder, ref JxlBasicInfo info);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderAddImageFrame(IntPtr frameSettings, ref JxlPixelFormat format, IntPtr buffer, UIntPtr size);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern void JxlEncoderCloseFrames(IntPtr encoder);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern void JxlEncoderCloseInput(IntPtr encoder);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static unsafe extern JxlEncoderStatus JxlEncoderProcessOutput(IntPtr encoder, byte** nextOut, UIntPtr* availOut);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern void JxlColorEncodingSetToSRGB(ref JxlColorEncoding colorEncoding, int isGray);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderSetColorEncoding(IntPtr encoder, ref JxlColorEncoding colorEncoding);
            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderAddJPEGFrame(IntPtr frameSettings, byte[] buffer, UIntPtr size);

            [DllImport(JxlLibrary, CallingConvention = CallingConvention.Cdecl)]
            public static extern JxlEncoderStatus JxlEncoderStoreJPEGMetadata(IntPtr encoder, int storeJpegMetadata);

            #endregion

            #region Enums

            public enum JxlDecoderStatus
            {
                Success = 0,
                Error = 1,
                NeedMoreInput = 2,
                NeedImageOutBuffer = 5,
                BasicInfo = 0x40,
                FullImage = 0x1000,
            }

            public enum JxlEncoderStatus
            {
                Success = 0,
                Error = 1,
                NeedMoreOutput = 2,
            }

            public enum JxlDataType
            {
                Uint8 = 2,
            }

            public enum JxlEncoderFrameSettingId
            {
                Effort = 0,

                DecodingSpeed = 1,
            }

            #endregion

            #region Structures
            [StructLayout(LayoutKind.Sequential)]
            public struct JxlPixelFormat
            {
                public uint num_channels;
                public JxlDataType data_type;
                public uint endianness;
                public UIntPtr align;
            }
            [StructLayout(LayoutKind.Sequential)]
            public struct JxlBasicInfo
            {
                public uint have_container;
                public uint xsize;
                public uint ysize;
                public uint bits_per_sample;
                public uint exponent_bits_per_sample;
                public float intensity_target;
                public float min_nits;
                public uint relative_to_max_display;
                public float linear_below;
                public uint uses_original_profile;
                public uint have_preview;
                public uint have_animation;
                public uint orientation;
                public uint num_color_channels;
                public uint num_extra_channels;
                public uint alpha_bits;
                public uint alpha_exponent_bits;
                public uint alpha_premultiplied;
                public uint preview_xsize;
                public uint preview_ysize;
                public ulong animation_tps_numerator;
                public ulong animation_tps_denominator;
                public uint animation_num_loops;
                public uint animation_have_timecodes;
                public uint intrinsic_xsize;
                public uint intrinsic_ysize;
                [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
                public byte[] padding;
            }
            [StructLayout(LayoutKind.Sequential)]
            public struct JxlColorEncoding
            {
                public uint color_space;
                public uint white_point;
                public uint primaries;
                public uint transfer_function;
                public uint rendering_intent;
            }

            #endregion
        }

        #endregion

        #region API

        public static byte[] ConvertToJpeg(byte[] data)
        {
            if (!IsSupported(data))
                return data;

            try
            {
                using (Bitmap image = DecodeFromBytes(data))
                {
                    return image.ImageToJpegBytes();
                }
            }
            catch (Exception)
            {
                return data;
            }
        }

        private static Bitmap DecodeFromBytes(byte[] data)
        {
            IntPtr decoder = NativeMethods.JxlDecoderCreate(IntPtr.Zero);
            if (decoder == IntPtr.Zero)
                throw new Exception("Failed to create JXL decoder");

            try
            {
                const int eventsWanted = (int)(NativeMethods.JxlDecoderStatus.BasicInfo | NativeMethods.JxlDecoderStatus.FullImage);
                CheckDecoderStatus(
                    NativeMethods.JxlDecoderSubscribeEvents(decoder, eventsWanted),
                    "Failed to subscribe to decoder events");

                CheckDecoderStatus(
                    NativeMethods.JxlDecoderSetInput(decoder, data, new UIntPtr((ulong)data.Length)),
                    "Failed to set decoder input");

                return ProcessDecoderEvents(decoder);
            }
            finally
            {
                NativeMethods.JxlDecoderDestroy(decoder);
            }
        }

        public static bool IsSupported(byte[] data)
        {
            if (data == null || data.Length < 2 || !Environment.Is64BitProcess)
                return false;

            if (data.Length >= 12)
            {
                byte[] jxlSignature = { 0x00, 0x00, 0x00, 0x0C, 0x4A, 0x58, 0x4C, 0x20, 0x0D, 0x0A, 0x87, 0x0A };
                if (data.Take(12).SequenceEqual(jxlSignature))
                    return true;
            }

            if (data.Length >= 2)
            {
                byte[] jxlSignature = { 0xFF, 0x0A };
                if (data.Take(2).SequenceEqual(jxlSignature))
                    return true;
            }

            return false;
        }

        private static bool IsJpeg(byte[] data)
        {
            if (data == null || data.Length < 2)
                return false;

            byte[] jxlSignature = { 0xFF, 0xD8 };
            if (data.Take(2).SequenceEqual(jxlSignature))
                return true;

            return false;
        }

        public static byte[] ConvertToJpegXL(Bitmap bitmap, int quality = 70, bool lossless = true, int effort = 7, bool forceJpeg = false)
        {
            if (bitmap == null)
                throw new ArgumentNullException(nameof(bitmap));

            if (forceJpeg && lossless)
            {
                byte[] jpegData = bitmap.ImageToJpegBytes(quality);
                return ConvertJpegToJpegXL(jpegData, effort);
            }

            IntPtr encoder = NativeMethods.JxlEncoderCreate(IntPtr.Zero);
            if (encoder == IntPtr.Zero)
                throw new Exception("Failed to create JXL encoder");

            try
            {
                ConfigureEncoder(encoder, bitmap);

                IntPtr frameSettings = NativeMethods.JxlEncoderFrameSettingsCreate(encoder, IntPtr.Zero);
                ConfigureFrameSettings(frameSettings, quality, lossless, effort);

                AddBitmapFrame(encoder, frameSettings, bitmap);

                return GetEncodedOutput(encoder);
            }
            finally
            {
                NativeMethods.JxlEncoderDestroy(encoder);
            }
        }

        public static byte[] ConvertJpegToJpegXL(byte[] jpegData, int effort = 7)
        {
            if (!IsJpeg(jpegData))
                throw new ArgumentException("Input is not a valid JPEG file");

            IntPtr encoder = NativeMethods.JxlEncoderCreate(IntPtr.Zero);
            if (encoder == IntPtr.Zero)
                throw new Exception("Failed to create JXL encoder");

            try
            {
                CheckEncoderStatus(
                    NativeMethods.JxlEncoderStoreJPEGMetadata(encoder, 1),
                    "Failed to enable JPEG metadata storage");

                IntPtr frameSettings = NativeMethods.JxlEncoderFrameSettingsCreate(encoder, IntPtr.Zero);
                ConfigureFrameSettings(frameSettings, quality: 100, lossless: true, effort);

                CheckEncoderStatus(
                    NativeMethods.JxlEncoderAddJPEGFrame(frameSettings, jpegData, new UIntPtr((ulong)jpegData.Length)),
                    "Failed to add JPEG frame");

                return GetEncodedOutput(encoder);
            }
            finally
            {
                NativeMethods.JxlEncoderDestroy(encoder);
            }
        }

        #endregion

        #region Decoding

        private static Bitmap ProcessDecoderEvents(IntPtr decoder)
        {
            NativeMethods.JxlBasicInfo info = default;
            IntPtr pixels = IntPtr.Zero;
            int width = 0, height = 0;
            bool hasAlpha = false;

            try
            {
                while (true)
                {
                    var status = NativeMethods.JxlDecoderProcessInput(decoder);

                    switch (status)
                    {
                        case NativeMethods.JxlDecoderStatus.BasicInfo:
                            CheckDecoderStatus(
                                NativeMethods.JxlDecoderGetBasicInfo(decoder, out info),
                                "Failed to get basic info");

                            width = (int)info.xsize;
                            height = (int)info.ysize;
                            hasAlpha = info.num_extra_channels > 0;
                            break;

                        case NativeMethods.JxlDecoderStatus.NeedImageOutBuffer:
                            pixels = AllocateDecoderBuffer(decoder, width, height, hasAlpha);
                            break;

                        case NativeMethods.JxlDecoderStatus.FullImage:
                        case NativeMethods.JxlDecoderStatus.Success:
                            return ConvertPixelsToBitmap(pixels, width, height, hasAlpha);

                        default:
                            throw new Exception($"Decoder error: {status}");
                    }
                }
            }
            finally
            {
                if (pixels != IntPtr.Zero)
                    Marshal.FreeHGlobal(pixels);
            }
        }

        private static IntPtr AllocateDecoderBuffer(IntPtr decoder, int width, int height, bool hasAlpha)
        {
            var format = new NativeMethods.JxlPixelFormat
            {
                num_channels = hasAlpha ? 4u : 3u,
                data_type = NativeMethods.JxlDataType.Uint8,
                endianness = 0,
                align = UIntPtr.Zero
            };

            CheckDecoderStatus(
                NativeMethods.JxlDecoderImageOutBufferSize(decoder, ref format, out UIntPtr bufferSize),
                "Failed to get buffer size");

            IntPtr pixels = Marshal.AllocHGlobal((int)bufferSize);

            CheckDecoderStatus(
                NativeMethods.JxlDecoderSetImageOutBuffer(decoder, ref format, pixels, bufferSize),
                "Failed to set output buffer");

            return pixels;
        }

        private static Bitmap ConvertPixelsToBitmap(IntPtr pixels, int width, int height, bool hasAlpha)
        {
            if (pixels == IntPtr.Zero)
                throw new InvalidOperationException("No pixel data available");

            var pixelFormat = hasAlpha ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;
            Bitmap bitmap = new Bitmap(width, height, pixelFormat);

            BitmapData bmpData = bitmap.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.WriteOnly,
                pixelFormat);

            try
            {
                int srcBytesPerPixel = hasAlpha ? 4 : 3;
                int srcStride = width * srcBytesPerPixel;
                int dstBytesPerPixel = hasAlpha ? 4 : 3;

                unsafe
                {
                    CopyAndSwapChannels(
                        width, height,
                        srcStride, bmpData.Stride,
                        (byte*)pixels, (byte*)bmpData.Scan0,
                        hasAlpha, srcBytesPerPixel, dstBytesPerPixel,
                        rgbToBgr: true);
                }

                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
            finally
            {
                bitmap.UnlockBits(bmpData);
            }
        }

        #endregion

        #region Encoding

        private static void ConfigureEncoder(IntPtr encoder, Bitmap bitmap)
        {
            bool hasAlpha = bitmap.PixelFormat == PixelFormat.Format32bppArgb;

            var info = new NativeMethods.JxlBasicInfo
            {
                have_container = 0,
                xsize = (uint)bitmap.Width,
                ysize = (uint)bitmap.Height,
                bits_per_sample = 8,
                exponent_bits_per_sample = 0,
                intensity_target = 255.0f,
                min_nits = 0.0f,
                relative_to_max_display = 0,
                linear_below = 0.0f,
                uses_original_profile = 0,
                have_preview = 0,
                have_animation = 0,
                orientation = 1,
                num_color_channels = 3,
                num_extra_channels = hasAlpha ? 1u : 0u,
                alpha_bits = hasAlpha ? 8u : 0u,
                alpha_exponent_bits = 0,
                alpha_premultiplied = 0,
                preview_xsize = 0,
                preview_ysize = 0,
                animation_tps_numerator = 0,
                animation_tps_denominator = 0,
                animation_num_loops = 0,
                animation_have_timecodes = 0,
                intrinsic_xsize = (uint)bitmap.Width,
                intrinsic_ysize = (uint)bitmap.Height,
                padding = new byte[4]
            };

            CheckEncoderStatus(
                NativeMethods.JxlEncoderSetBasicInfo(encoder, ref info),
                "Failed to set basic info");

            var colorEncoding = new NativeMethods.JxlColorEncoding();
            NativeMethods.JxlColorEncodingSetToSRGB(ref colorEncoding, 0);

            CheckEncoderStatus(
                NativeMethods.JxlEncoderSetColorEncoding(encoder, ref colorEncoding),
                "Failed to set color encoding");
        }

        private static void ConfigureFrameSettings(IntPtr frameSettings, int quality, bool lossless, int effort)
        {
            if (lossless)
            {
                NativeMethods.JxlEncoderSetFrameLossless(frameSettings, 1);
            }
            else
            {
                float distance = 0.1f + (100 - quality) * 0.09f;
                CheckEncoderStatus(
                    NativeMethods.JxlEncoderSetFrameDistance(frameSettings, distance),
                   "Failed to set frame distance");
            }

            CheckEncoderStatus(
                NativeMethods.JxlEncoderFrameSettingsSetOption(
                    frameSettings,
                    NativeMethods.JxlEncoderFrameSettingId.Effort,
                    effort),
               "Failed to set effort");
        }

        private static void AddBitmapFrame(IntPtr encoder, IntPtr frameSettings, Bitmap bitmap)
        {
            bool hasAlpha = bitmap.PixelFormat == PixelFormat.Format32bppArgb;
            int bytesPerPixel = hasAlpha ? 4 : 3;
            int stride = bitmap.Width * bytesPerPixel;
            int bufferSize = bitmap.Height * stride;

            IntPtr pixels = Marshal.AllocHGlobal(bufferSize);
            try
            {
                BitmapData bmpData = bitmap.LockBits(
                    new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    ImageLockMode.ReadOnly,
                    bitmap.PixelFormat);

                try
                {
                    int srcBytesPerPixel = hasAlpha ? 4 : 3;

                    unsafe
                    {
                        CopyAndSwapChannels(
                            bitmap.Width, bitmap.Height,
                            bmpData.Stride, stride,
                            (byte*)bmpData.Scan0, (byte*)pixels,
                            hasAlpha, srcBytesPerPixel, bytesPerPixel,
                            rgbToBgr: false);
                    }
                }
                finally
                {
                    bitmap.UnlockBits(bmpData);
                }

                var format = new NativeMethods.JxlPixelFormat
                {
                    num_channels = (uint)bytesPerPixel,
                    data_type = NativeMethods.JxlDataType.Uint8,
                    endianness = 0,
                    align = new UIntPtr((ulong)stride)
                };

                CheckEncoderStatus(
                    NativeMethods.JxlEncoderAddImageFrame(frameSettings, ref format, pixels, new UIntPtr((ulong)bufferSize)),
                    "Failed to add image frame");
            }
            finally
            {
                if (pixels != IntPtr.Zero)
                    Marshal.FreeHGlobal(pixels);
            }
        }

        private static byte[] GetEncodedOutput(IntPtr encoder)
        {
            NativeMethods.JxlEncoderCloseFrames(encoder);
            NativeMethods.JxlEncoderCloseInput(encoder);

            var outputList = new List<byte>();
            byte[] outputBuffer = new byte[64 * 1024];

            GCHandle handle = GCHandle.Alloc(outputBuffer, GCHandleType.Pinned);
            try
            {
                unsafe
                {
                    byte* bufferPtr = (byte*)handle.AddrOfPinnedObject();

                    while (true)
                    {
                        byte* nextOut = bufferPtr;
                        UIntPtr availOut = new UIntPtr((ulong)outputBuffer.Length);

                        var status = NativeMethods.JxlEncoderProcessOutput(encoder, &nextOut, &availOut);

                        int bytesWritten = (int)(nextOut - bufferPtr);

                        if (bytesWritten > 0)
                            outputList.AddRange(outputBuffer.Take(bytesWritten));

                        if (status == NativeMethods.JxlEncoderStatus.Success)
                            break;
                        else if (status == NativeMethods.JxlEncoderStatus.NeedMoreOutput)
                            continue;
                        else
                            throw new Exception($"Encoder error: {status}");
                    }
                }
            }
            finally
            {
                handle.Free();
            }

            return outputList.ToArray();
        }

        #endregion

        #region Helper Methods

        private static unsafe void CopyAndSwapChannels(
            int width, int height,
            int srcStride, int dstStride,
            byte* srcScan0, byte* dstScan0,
            bool hasAlpha,
            int srcBytesPerPixel, int dstBytesPerPixel,
            bool rgbToBgr)
        {
            for (int y = 0; y < height; y++)
            {
                byte* srcRow = srcScan0 + (y * srcStride);
                byte* dstRow = dstScan0 + (y * dstStride);

                for (int x = 0; x < width; x++)
                {
                    int srcPos = x * srcBytesPerPixel;
                    int dstPos = x * dstBytesPerPixel;

                    if (rgbToBgr)
                    {
                        dstRow[dstPos + 0] = srcRow[srcPos + 2];
                        dstRow[dstPos + 1] = srcRow[srcPos + 1];
                        dstRow[dstPos + 2] = srcRow[srcPos + 0];
                        if (hasAlpha)
                            dstRow[dstPos + 3] = srcRow[srcPos + 3];
                    }
                    else
                    {
                        dstRow[dstPos + 0] = srcRow[srcPos + 2];
                        dstRow[dstPos + 1] = srcRow[srcPos + 1];
                        dstRow[dstPos + 2] = srcRow[srcPos + 0];
                        if (hasAlpha)
                            dstRow[dstPos + 3] = srcRow[srcPos + 3];
                    }
                }
            }
        }

        private static void CheckDecoderStatus(NativeMethods.JxlDecoderStatus status, string message)
        {
            if (status != NativeMethods.JxlDecoderStatus.Success)
                throw new Exception($"{message}: {status}");
        }

        private static void CheckEncoderStatus(NativeMethods.JxlEncoderStatus status, string message)
        {
            if (status != NativeMethods.JxlEncoderStatus.Success)
                throw new Exception($"{message}: {status}");
        }

        #endregion
    }
}