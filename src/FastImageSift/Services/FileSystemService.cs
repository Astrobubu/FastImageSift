using FastImageSift.Helpers;
using FastImageSift.Models;

namespace FastImageSift.Services;

public class FileSystemService : IDisposable
{
    private readonly string _undoFolder;
    private readonly Dictionary<string, string> _undoMapping; // originalPath -> undoPath
    private bool _disposed;

    public FileSystemService()
    {
        _undoFolder = Path.Combine(Path.GetTempPath(), "FastImageSift_Undo_" + Guid.NewGuid().ToString("N")[..8]);
        _undoMapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(_undoFolder);
    }

    /// <summary>
    /// Moves files to Recycle Bin after backing them up for undo
    /// </summary>
    /// <returns>List of paths that were successfully deleted</returns>
    public List<string> DeleteToRecycleBin(ImagePair pair)
    {
        var deletedPaths = new List<string>();

        foreach (var file in pair.AllFiles)
        {
            var originalPath = file.FullPath;

            if (!File.Exists(originalPath))
                continue;

            // Create backup copy for undo
            var undoPath = Path.Combine(_undoFolder, Guid.NewGuid().ToString("N") + Path.GetExtension(originalPath));
            try
            {
                File.Copy(originalPath, undoPath, overwrite: true);
                _undoMapping[originalPath] = undoPath;
            }
            catch
            {
                // If backup fails, still try to delete (user can restore from Recycle Bin manually)
            }

            if (RecycleBinHelper.MoveToRecycleBin(originalPath))
            {
                deletedPaths.Add(originalPath);
            }
            else
            {
                // Delete failed, remove undo mapping
                if (_undoMapping.ContainsKey(originalPath))
                {
                    try { File.Delete(_undoMapping[originalPath]); } catch { }
                    _undoMapping.Remove(originalPath);
                }
            }
        }

        return deletedPaths;
    }

    /// <summary>
    /// Restores a file from the undo backup
    /// </summary>
    public bool RestoreFile(string originalPath)
    {
        if (!_undoMapping.TryGetValue(originalPath, out var undoPath))
            return false;

        if (!File.Exists(undoPath))
            return false;

        try
        {
            // Ensure directory exists
            var dir = Path.GetDirectoryName(originalPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.Copy(undoPath, originalPath, overwrite: true);
            File.Delete(undoPath);
            _undoMapping.Remove(originalPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Restores all files for a deleted item
    /// </summary>
    public bool RestoreDeletedItem(DeletedItem item)
    {
        bool allRestored = true;
        foreach (var path in item.DeletedPaths)
        {
            if (!RestoreFile(path))
                allRestored = false;
        }
        return allRestored;
    }

    /// <summary>
    /// Moves files to a destination folder based on finalize options
    /// </summary>
    public void MoveForFinalize(ImagePair pair, string destinationFolder, FinalizeOptions options)
    {
        Directory.CreateDirectory(destinationFolder);

        if (pair.IsPaired)
        {
            switch (options.PairedAction)
            {
                case PairedFileAction.KeepBoth:
                    MoveFile(pair.JpegFile!.FullPath, destinationFolder);
                    MoveFile(pair.RawFile!.FullPath, destinationFolder);
                    break;
                case PairedFileAction.KeepRawOnly:
                    MoveFile(pair.RawFile!.FullPath, destinationFolder);
                    break;
                case PairedFileAction.KeepJpegOnly:
                    MoveFile(pair.JpegFile!.FullPath, destinationFolder);
                    break;
            }
        }
        else if (options.KeepUnpairedFiles)
        {
            // Unpaired file - keep it
            MoveFile(pair.DisplayFile.FullPath, destinationFolder);
        }
    }

    private void MoveFile(string sourcePath, string destinationFolder)
    {
        if (!File.Exists(sourcePath))
            return;

        var fileName = Path.GetFileName(sourcePath);
        var destPath = Path.Combine(destinationFolder, fileName);

        // Handle duplicate filenames
        if (File.Exists(destPath))
        {
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var ext = Path.GetExtension(fileName);
            int counter = 1;

            do
            {
                destPath = Path.Combine(destinationFolder, $"{baseName}_{counter}{ext}");
                counter++;
            } while (File.Exists(destPath));
        }

        File.Move(sourcePath, destPath);
    }

    /// <summary>
    /// Clears the undo folder (call when app closes or folder changes)
    /// </summary>
    public void ClearUndoHistory()
    {
        _undoMapping.Clear();
        try
        {
            if (Directory.Exists(_undoFolder))
                Directory.Delete(_undoFolder, recursive: true);
            Directory.CreateDirectory(_undoFolder);
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            if (Directory.Exists(_undoFolder))
                Directory.Delete(_undoFolder, recursive: true);
        }
        catch { }
    }
}
