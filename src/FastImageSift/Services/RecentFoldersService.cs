namespace FastImageSift.Services;

/// <summary>
/// Tracks recently opened folders, persisted to user's AppData.
/// </summary>
public class RecentFoldersService
{
    private const int MaxRecent = 10;
    private readonly string _filePath;
    private List<string> _recentFolders = new();

    public RecentFoldersService()
    {
        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FastImageSift");
        Directory.CreateDirectory(appData);
        _filePath = Path.Combine(appData, "recent_folders.txt");
        Load();
    }

    public IReadOnlyList<string> RecentFolders => _recentFolders;

    public void AddFolder(string folderPath)
    {
        // Remove if already exists (will re-add at top)
        _recentFolders.RemoveAll(f => f.Equals(folderPath, StringComparison.OrdinalIgnoreCase));
        _recentFolders.Insert(0, folderPath);

        // Trim to max
        if (_recentFolders.Count > MaxRecent)
            _recentFolders = _recentFolders.Take(MaxRecent).ToList();

        Save();
    }

    private void Load()
    {
        if (!File.Exists(_filePath))
            return;

        _recentFolders = File.ReadAllLines(_filePath)
            .Where(l => !string.IsNullOrWhiteSpace(l) && Directory.Exists(l))
            .Take(MaxRecent)
            .ToList();
    }

    private void Save()
    {
        File.WriteAllLines(_filePath, _recentFolders);
    }
}
