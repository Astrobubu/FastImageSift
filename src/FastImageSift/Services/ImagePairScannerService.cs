using FastImageSift.Models;

namespace FastImageSift.Services;

public class ImagePairScannerService
{
    /// <summary>
    /// Scans a folder and returns grouped image pairs
    /// </summary>
    public List<ImagePair> ScanFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
            return new List<ImagePair>();

        var files = Directory.EnumerateFiles(folderPath)
            .Where(ImageFile.IsSupported)
            .Select(f => new ImageFile(f))
            .ToList();

        var pairDict = new Dictionary<string, ImagePair>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            if (!pairDict.TryGetValue(file.BaseName, out var pair))
            {
                pair = new ImagePair(file.BaseName);
                pairDict[file.BaseName] = pair;
            }
            pair.AddFile(file);
        }

        // Sort by filename for consistent ordering
        return pairDict.Values
            .OrderBy(p => p.BaseName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Gets the source folder from a pair
    /// </summary>
    public static string? GetSourceFolder(ImagePair? pair)
    {
        var file = pair?.DisplayFile;
        return file != null ? Path.GetDirectoryName(file.FullPath) : null;
    }
}
