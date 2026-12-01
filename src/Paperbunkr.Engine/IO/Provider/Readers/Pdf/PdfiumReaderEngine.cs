using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using PDFiumSharp;
using PDFiumSharp.Enums;
using cYo.Common.Drawing;
using cYo.Projects.ComicRack.Engine.IO.Provider.Native;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Readers.Pdf
{
    public class PdfiumReaderEngine : IComicAccessor
    {
        static PdfiumReaderEngine()
        {
            string resolvedPath = NativeInterop.ResolveNativeAssetPath(typeof(PdfDocument).Assembly, "pdfium.dll");

            NativeLibrary.SetDllImportResolver(typeof(PdfDocument).Assembly, (name, requestingAssembly, searchPath) =>
            {
                if (name != "pdfium_x64" && name != "pdfium_x86" && name != "pdfium_arm64")
                {
                    return IntPtr.Zero;
                }

                return NativeLibrary.TryLoad(resolvedPath, out IntPtr handle) ? handle : IntPtr.Zero;
            });
        }

        public IEnumerable<ProviderImageInfo> GetEntryList(string source)
        {
            using (var pdfDocument = new PdfDocument(source))
            {
                for (int i = 0; i < pdfDocument.Pages.Count; i++)
                {
                    using (PdfPage pdfPage = pdfDocument.Pages[i])
                    {
                        yield return new ProviderImageInfo(i);
                    }
                }
            }

        }

        public bool IsFormat(string source)
        {
            throw new NotImplementedException();
        }

        internal static Action<int> OnPageLoaded;

        public byte[] ReadByteImage(string source, ProviderImageInfo info)
        {
            var doc = new PdfDocument(source);
            try
            {
                OnPageLoaded?.Invoke(info.Index);
                using (PdfPage pdfPage = doc.Pages[info.Index])
                {
                    return RenderPage(pdfPage);
                }
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                ((System.IDisposable)doc).Dispose();
            }
        }

        private byte[] RenderPage(PdfPage pdfPage)
        {
            try
            {
                Size size = CalculateSize(pdfPage.Width, pdfPage.Height);
                using (Bitmap bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb))
                {
                    pdfPage.Render(bitmap);
                    return bitmap.ImageToBytes(ImageFormat.Jpeg);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public bool SupportsSession => true;

        public IComicAccessorSession OpenSession(string source)
        {
            try
            {
                return new PdfiumAccessorSession(this, new PdfDocument(source));
            }
            catch
            {
                return null;
            }
        }

        private sealed class PdfiumAccessorSession : IComicAccessorSession
        {
            private const int MaxOpenPages = 3;

            private readonly PdfiumReaderEngine _owner;
            private readonly PdfDocument _doc;
            private readonly Dictionary<int, PdfPage> _pages = new Dictionary<int, PdfPage>();
            private readonly LinkedList<int> _lru = new LinkedList<int>();

            public PdfiumAccessorSession(PdfiumReaderEngine owner, PdfDocument doc)
            {
                _owner = owner;
                _doc = doc;
            }

            public int Count => _doc.Pages.Count;

            public byte[] ReadEntryBytes(string entryName)
            {
                if (!int.TryParse(entryName, out int index) || index < 0 || index >= _doc.Pages.Count)
                {
                    return null;
                }

                try
                {
                    return _owner.RenderPage(GetOrLoadPage(index));
                }
                catch (Exception)
                {
                    return null;
                }
            }

            private PdfPage GetOrLoadPage(int index)
            {
                if (_pages.TryGetValue(index, out PdfPage cached))
                {
                    _lru.Remove(index);
                    _lru.AddFirst(index);
                    return cached;
                }

                OnPageLoaded?.Invoke(index);
                PdfPage page = _doc.Pages[index];
                _pages[index] = page;
                _lru.AddFirst(index);

                while (_lru.Count > MaxOpenPages)
                {
                    int evict = _lru.Last.Value;
                    _lru.RemoveLast();
                    if (_pages.Remove(evict, out PdfPage stale))
                    {
                        try { stale.Dispose(); } catch { }
                    }
                }

                return page;
            }

            public void Dispose()
            {
                foreach (PdfPage page in _pages.Values)
                {
                    try { page.Dispose(); } catch { }
                }
                _pages.Clear();
                _lru.Clear();
                ((System.IDisposable)_doc).Dispose();
            }
        }

        private Size CalculateSize(double width, double height)
        {
            Size maxSize = EngineConfiguration.Default.PdfiumImageSize;

            int maxWidth = maxSize.Width;
            int maxHeight = maxSize.Height;

            int targeWidth = (int)((width * maxHeight) / height);
            int targeHeight = (int)((height * maxWidth) / width);

            Size outSize = width > height ? new Size(targeWidth, maxHeight) : new Size(maxWidth, targeHeight);

            return outSize;
        }

        public T ReadInfo<T>(string source) where T : ComicInfo => null;

        public bool WriteInfo(string source, ComicInfo info) => false;
    }
}
