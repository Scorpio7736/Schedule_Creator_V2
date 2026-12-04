using System.IO;
using System.Windows.Media.Imaging;

namespace Schedule_Creator_V2.Services.Email;

internal static class LocalEmailImage
{
    internal const int MaxFileBytes = 10 * 1024 * 1024;
    internal const int MaxDimension = 4096;
    private const long MaxTotalPixels = 16_000_000;

    internal static bool TryGetPath(string source, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(source) ||
            source.Contains("://", StringComparison.Ordinal) ||
            (Uri.TryCreate(source, UriKind.Absolute, out var uri) && !uri.IsFile) ||
            source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (source.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Email images must use a local file. Network and device paths are blocked.");
        }

        path = Path.GetFullPath(source);
        string root = Path.GetPathRoot(path)!;
        if (new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram or DriveType.CDRom))
        {
            throw new InvalidOperationException("Email images must use a local drive.");
        }

        string current = root;
        try
        {
            foreach (string part in path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Contains(':'))
                {
                    throw new InvalidOperationException("Email images cannot use alternate data streams.");
                }

                current = Path.Combine(current, part);
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidOperationException("Email images cannot use linked or redirected paths.");
                }
            }
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }

        return File.Exists(path);
    }

    internal static string Embed(string source)
    {
        if (!TryGetPath(source, out string path))
        {
            throw new InvalidOperationException("The selected local image file could not be found.");
        }

        string expectedMime = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => throw new InvalidOperationException("Unsupported image format. Use JPEG, PNG, GIF, or BMP.")
        };

        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long length = file.Length;
        if (length is <= 0 or > MaxFileBytes)
        {
            throw new InvalidOperationException("Email images must be nonempty and at most 10 MiB.");
        }

        byte[] bytes = new byte[(int)length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1)
        {
            throw new InvalidOperationException("The image changed while it was being read.");
        }

        ValidateImage(bytes, expectedMime);
        return $"data:{expectedMime};base64,{Convert.ToBase64String(bytes)}";
    }

    private static void ValidateImage(byte[] bytes, string expectedMime)
    {
        long totalPixels = 0;
        try
        {
            using var data = new MemoryStream(bytes, writable: false);
            var decoder = BitmapDecoder.Create(data, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            string? actualMime = decoder switch
            {
                JpegBitmapDecoder => "image/jpeg",
                PngBitmapDecoder => "image/png",
                GifBitmapDecoder => "image/gif",
                BmpBitmapDecoder => "image/bmp",
                _ => null
            };
            if (actualMime != expectedMime || decoder.Frames.Count == 0)
            {
                throw new InvalidOperationException("The image contents must match its file extension.");
            }

            foreach (BitmapFrame frame in decoder.Frames)
            {
                int width = frame.PixelWidth;
                int height = frame.PixelHeight;
                totalPixels += (long)width * height;
                if (width is <= 0 or > MaxDimension || height is <= 0 or > MaxDimension ||
                    totalPixels > MaxTotalPixels)
                {
                    throw new InvalidOperationException(
                        "Email images must be at most 4,096 pixels per side and 16 million pixels across all frames.");
                }
            }
        }
        catch (Exception exception) when (exception is FormatException or NotSupportedException or IOException)
        {
            throw new InvalidOperationException("The selected file is not a readable JPEG, PNG, GIF, or BMP image.", exception);
        }
    }
}
