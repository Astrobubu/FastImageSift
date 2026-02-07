namespace FastImageSift.Services;

/// <summary>
/// Persists deletion progress to a file in the image folder.
/// If the app crashes, reopening the folder skips already-deleted images.
/// </summary>
public class SessionService
{
    private const string SessionFileName = ".fastimagsift";
    private string? _sessionFilePath;
    private HashSet<string> _deletedBaseNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Loads an existing session file for the folder, returns set of deleted base names
    /// </summary>
    public HashSet<string> LoadSession(string folderPath)
    {
        _sessionFilePath = Path.Combine(folderPath, SessionFileName);
        _deletedBaseNames.Clear();

        if (File.Exists(_sessionFilePath))
        {
            foreach (var line in File.ReadAllLines(_sessionFilePath))
            {
                var trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                    _deletedBaseNames.Add(trimmed);
            }
        }

        return _deletedBaseNames;
    }

    /// <summary>
    /// Appends a deleted base name to the session file
    /// </summary>
    public void AppendDeletion(string baseName)
    {
        if (_sessionFilePath == null) return;

        _deletedBaseNames.Add(baseName);
        File.AppendAllText(_sessionFilePath, baseName + Environment.NewLine);
    }

    /// <summary>
    /// Removes a base name from the session (undo) and rewrites the file
    /// </summary>
    public void RemoveDeletion(string baseName)
    {
        if (_sessionFilePath == null) return;

        _deletedBaseNames.Remove(baseName);
        RewriteSessionFile();
    }

    /// <summary>
    /// Clears the session file (e.g., after finalization)
    /// </summary>
    public void ClearSession()
    {
        if (_sessionFilePath != null && File.Exists(_sessionFilePath))
        {
            File.Delete(_sessionFilePath);
        }
        _deletedBaseNames.Clear();
    }

    private void RewriteSessionFile()
    {
        if (_sessionFilePath == null) return;

        if (_deletedBaseNames.Count == 0)
        {
            if (File.Exists(_sessionFilePath))
                File.Delete(_sessionFilePath);
            return;
        }

        File.WriteAllLines(_sessionFilePath, _deletedBaseNames);
    }
}
