#nullable enable annotations
using System;
using System.Runtime.InteropServices;

namespace cYo.Projects.ComicRack.Engine.IO.Provider.Native
{
	public static class PdfiumNative
	{
		private const string LibraryName = "pdfium";

		static PdfiumNative()
		{
			NativeInterop.RegisterResolver(typeof(PdfiumNative).Assembly, LibraryName);
		}

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDF_InitLibrary();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDF_DestroyLibrary();

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern IntPtr FPDF_LoadDocument(string filePath, string password);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDF_CloseDocument(IntPtr document);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern int FPDF_GetPageCount(IntPtr document);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDF_ClosePage(IntPtr page);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern double FPDF_GetPageWidth(IntPtr page);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern double FPDF_GetPageHeight(IntPtr page);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFBitmap_Create(int width, int height, int alpha);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern int FPDFBitmap_GetStride(IntPtr bitmap);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDFBitmap_Destroy(IntPtr bitmap);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFText_LoadPage(IntPtr page);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void FPDFText_ClosePage(IntPtr textPage);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern int FPDFText_CountChars(IntPtr textPage);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern int FPDFText_GetText(IntPtr textPage, int startIndex, int count, [Out] byte[] result);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern uint FPDF_GetMetaText(IntPtr document, string tag, byte[]? buffer, uint buflen);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFBookmark_GetFirstChild(IntPtr document, IntPtr bookmark);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFBookmark_GetNextSibling(IntPtr document, IntPtr bookmark);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern uint FPDFBookmark_GetTitle(IntPtr bookmark, byte[]? buffer, uint buflen);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr FPDFBookmark_GetDest(IntPtr document, IntPtr bookmark);

		[DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
		public static extern int FPDFDest_GetDestPageIndex(IntPtr document, IntPtr dest);
	}
}
