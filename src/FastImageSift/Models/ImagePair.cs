namespace FastImageSift.Models;

public class ImagePair
{
    public string BaseName { get; }
    public ImageFile? JpegFile { get; private set; }
    public ImageFile? RawFile { get; private set; }

    public bool HasJpeg => JpegFile != null;
    public bool HasRaw => RawFile != null;
    public bool IsPaired => HasJpeg && HasRaw;

    /// <summary>
    /// The file to display - prefer JPEG for speed, fall back to RAW
    /// </summary>
    public ImageFile DisplayFile => JpegFile ?? RawFile!;

    /// <summary>
    /// All files in this pair
    /// </summary>
    public IEnumerable<ImageFile> AllFiles
    {
        get
        {
            if (JpegFile != null) yield return JpegFile;
            if (RawFile != null) yield return RawFile;
        }
    }

    public ImagePair(string baseName)
    {
        BaseName = baseName;
    }

    public void AddFile(ImageFile file)
    {
        if (file.Type == ImageType.Jpeg)
            JpegFile = file;
        else
            RawFile = file;
    }

    public void RemoveFile(ImageFile file)
    {
        if (file.Type == ImageType.Jpeg && JpegFile?.FullPath == file.FullPath)
            JpegFile = null;
        else if (file.Type == ImageType.Raw && RawFile?.FullPath == file.FullPath)
            RawFile = null;
    }

    public bool IsEmpty => !HasJpeg && !HasRaw;
}
