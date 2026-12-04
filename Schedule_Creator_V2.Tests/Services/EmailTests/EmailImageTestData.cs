using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Schedule_Creator_V2.Tests.Services.Email;

internal static class EmailImageTestData
{
    internal static byte[] Create(string extension, int width = 1)
    {
        BitmapEncoder encoder = extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder(),
            ".png" => new PngBitmapEncoder(),
            ".gif" => new GifBitmapEncoder(),
            ".bmp" => new BmpBitmapEncoder(),
            _ => throw new ArgumentException("Unsupported test image format.", nameof(extension))
        };
        int stride = width * 3;
        var bitmap = BitmapSource.Create(width, 1, 96, 96, PixelFormats.Bgr24, null, new byte[stride], stride);
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
