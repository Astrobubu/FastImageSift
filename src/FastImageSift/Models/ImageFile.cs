namespace FastImageSift.Models;

public enum ImageType
{
    Jpeg,
    Raw
}

public class ImageFile
{
    public string FullPath { get; }
    public string FileName { get; }
    public string BaseName { get; } // Filename without extension
    public string Extension { get; }
    public ImageType Type { get; }

    private static readonly HashSet<string> RawExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".nef", ".cr2", ".cr3", ".arw", ".orf", ".rw2", ".dng", ".raf"
    };

    private static readonly HashSet<string> JpegExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg"
    };

    public ImageFile(string fullPath)
    {
        FullPath = fullPath;
        FileName = Path.GetFileName(fullPath);
        Extension = Path.GetExtension(fullPath);
        BaseName = Path.GetFileNameWithoutExtension(fullPath);
        Type = DetermineType(Extension);
    }

    private static ImageType DetermineType(string extension)
    {
        if (RawExtensions.Contains(extension))
            return ImageType.Raw;
        return ImageType.Jpeg;
    }

    public static bool IsSupported(string path)
    {
        var ext = Path.GetExtension(path);
        return RawExtensions.Contains(ext) || JpegExtensions.Contains(ext);
    }

    public static bool IsRaw(string path)
    {
        return RawExtensions.Contains(Path.GetExtension(path));
    }

    public static bool IsJpeg(string path)
    {
        return JpegExtensions.Contains(Path.GetExtension(path));
    }
}
