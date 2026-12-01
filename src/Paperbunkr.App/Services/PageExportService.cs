using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

public enum PageExportFormat
{
    Png,
    Jpeg,
}

public static class PageExportService
{
    private const int JpegQuality = 90;

    public static bool TryExport(Bitmap page, string destPath, PageExportFormat format)
    {
        try
        {
            if (format == PageExportFormat.Jpeg)
            {
                page.Save(destPath, new JpegBitmapEncoderOptions { Quality = JpegQuality });
            }
            else
            {
                page.Save(destPath, PngBitmapEncoderOptions.Default);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
