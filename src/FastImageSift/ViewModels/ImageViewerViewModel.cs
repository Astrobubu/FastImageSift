using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FastImageSift.Models;
using FastImageSift.Services;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage.Pickers;

namespace FastImageSift.ViewModels;

public partial class ImageViewerViewModel : ObservableObject, IDisposable
{
    private readonly ImagePairScannerService _scanner;
    private readonly ImageLoaderService _loader;
    private readonly ImageCacheService _cache;
    private readonly DeleteHistoryService _deleteHistory;
    private readonly FileSystemService _fileSystem;
    private readonly SessionService _session;
    private readonly RecentFoldersService _recentFolders;

    private List<ImagePair> _pairs = new();
    private string? _currentFolder;
    private bool _disposed;
    private int _lastDirection = 1;

    [ObservableProperty]
    private WriteableBitmap? _currentImage;

    [ObservableProperty]
    private int _currentIndex;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private string _currentFileName = "";

    [ObservableProperty]
    private bool _hasRawPair;

    [ObservableProperty]
    private bool _hasImages;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _statusText = "Open a folder to begin (Ctrl+O)";

    public bool CanUndo => _deleteHistory.CanUndo;
    public IReadOnlyList<string> RecentFolders => _recentFolders.RecentFolders;

    public ImageViewerViewModel()
    {
        _scanner = new ImagePairScannerService();
        _loader = new ImageLoaderService();
        _cache = new ImageCacheService(_loader);
        _deleteHistory = new DeleteHistoryService();
        _fileSystem = new FileSystemService();
        _session = new SessionService();
        _recentFolders = new RecentFoldersService();
    }

    [RelayCommand]
    public async Task OpenFolderAsync()
    {
        var picker = new FolderPicker();
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        picker.FileTypeFilter.Add("*");

        // Initialize with window handle
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.Current.GetMainWindow());
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder != null)
        {
            await LoadFolderAsync(folder.Path);
        }
    }

    public async Task LoadFolderAsync(string folderPath)
    {
        IsLoading = true;
        StatusText = "Loading...";

        try
        {
            // Clear previous state
            _cache.Clear();
            _deleteHistory.Clear();
            _fileSystem.ClearUndoHistory();

            _currentFolder = folderPath;
            _recentFolders.AddFolder(folderPath);
            var deletedNames = _session.LoadSession(folderPath);
            _pairs = _scanner.ScanFolder(folderPath);

            // Filter out previously deleted images (session recovery)
            if (deletedNames.Count > 0)
            {
                _pairs = _pairs.Where(p => !deletedNames.Contains(p.BaseName)).ToList();
            }

            TotalCount = _pairs.Count;
            HasImages = _pairs.Count > 0;

            if (HasImages)
            {
                CurrentIndex = 0;
                await DisplayCurrentImageAsync();
            }
            else
            {
                CurrentImage = null;
                CurrentFileName = "";
                HasRawPair = false;
                StatusText = "No images found in folder";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task NextImageAsync()
    {
        if (!HasImages || CurrentIndex >= _pairs.Count - 1)
            return;

        _lastDirection = 1;
        CurrentIndex++;
        await DisplayCurrentImageAsync();
    }

    [RelayCommand]
    public async Task PreviousImageAsync()
    {
        if (!HasImages || CurrentIndex <= 0)
            return;

        _lastDirection = -1;
        CurrentIndex--;
        await DisplayCurrentImageAsync();
    }

    [RelayCommand]
    public async Task DeleteCurrentAsync()
    {
        if (!HasImages)
            return;

        var pair = _pairs[CurrentIndex];
        var deletedIndex = CurrentIndex;

        // Save to session file immediately (crash-safe)
        _session.AppendDeletion(pair.BaseName);

        // Remove from list and update UI first (snappy)
        _pairs.RemoveAt(CurrentIndex);
        TotalCount = _pairs.Count;

        if (_pairs.Count == 0)
        {
            HasImages = false;
            CurrentImage = null;
            CurrentFileName = "";
            HasRawPair = false;
            StatusText = "All images deleted";
        }
        else
        {
            if (CurrentIndex >= _pairs.Count)
                CurrentIndex = _pairs.Count - 1;

            await DisplayCurrentImageAsync();
        }

        // Recycle bin + undo stack in background (don't block UI)
        _ = Task.Run(() =>
        {
            var deletedPaths = _fileSystem.DeleteToRecycleBin(pair);
            if (deletedPaths.Count > 0)
            {
                var deletedItem = new DeletedItem(pair, deletedIndex, deletedPaths);
                _deleteHistory.PushDelete(deletedItem);

                foreach (var path in deletedPaths)
                    _cache.Invalidate(path);
            }
        });

        OnPropertyChanged(nameof(CanUndo));
    }

    [RelayCommand]
    public async Task UndoDeleteAsync()
    {
        var item = _deleteHistory.PopUndo();
        if (item == null)
            return;

        // Restore files
        if (_fileSystem.RestoreDeletedItem(item))
        {
            // Remove from session log
            _session.RemoveDeletion(item.Pair.BaseName);

            // Re-insert pair at original position
            var insertIndex = Math.Min(item.OriginalIndex, _pairs.Count);
            _pairs.Insert(insertIndex, item.Pair);
            TotalCount = _pairs.Count;
            HasImages = true;

            // Navigate to restored image
            CurrentIndex = insertIndex;
            await DisplayCurrentImageAsync();
        }

        OnPropertyChanged(nameof(CanUndo));
    }

    private async Task DisplayCurrentImageAsync()
    {
        if (!HasImages || CurrentIndex < 0 || CurrentIndex >= _pairs.Count)
            return;

        var pair = _pairs[CurrentIndex];
        var displayFile = pair.DisplayFile;

        CurrentFileName = displayFile.FileName;
        HasRawPair = pair.HasRaw;
        UpdateStatusText();

        IsLoading = true;
        try
        {
            var loaded = await _cache.GetImageAsync(displayFile.FullPath);
            if (loaded != null)
            {
                var bitmap = new WriteableBitmap(loaded.Width, loaded.Height);
                using (var stream = bitmap.PixelBuffer.AsStream())
                {
                    await stream.WriteAsync(loaded.PixelData.AsMemory());
                }
                bitmap.Invalidate();
                CurrentImage = bitmap;
            }

            // Trigger preloading
            _cache.PreloadAround(_pairs, CurrentIndex, _lastDirection);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateStatusText()
    {
        if (HasImages)
        {
            StatusText = $"{CurrentIndex + 1}/{TotalCount}";
        }
    }

    public IReadOnlyList<ImagePair> Pairs => _pairs.AsReadOnly();

    public async Task GoToImageAsync(int index)
    {
        if (!HasImages || index < 0 || index >= _pairs.Count || index == CurrentIndex)
            return;

        _lastDirection = index > CurrentIndex ? 1 : -1;
        CurrentIndex = index;
        await DisplayCurrentImageAsync();
    }

    public void GoBack()
    {
        _pairs.Clear();
        _currentFolder = null;
        _cache.Clear();
        _deleteHistory.Clear();
        _fileSystem.ClearUndoHistory();

        TotalCount = 0;
        HasImages = false;
        CurrentImage = null;
        CurrentFileName = "";
        HasRawPair = false;
        StatusText = "Open a folder to begin (Ctrl+O)";
        OnPropertyChanged(nameof(CanUndo));
    }

    public ImagePair? GetCurrentPair()
    {
        if (!HasImages || CurrentIndex < 0 || CurrentIndex >= _pairs.Count)
            return null;
        return _pairs[CurrentIndex];
    }

    public string? GetCurrentFolder() => _currentFolder;

    public List<ImagePair> GetRemainingPairs() => _pairs.ToList();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cache.Dispose();
        _loader.Dispose();
        _fileSystem.Dispose();
    }
}

// Extension to get main window from App
public static class AppExtensions
{
    private static Microsoft.UI.Xaml.Window? _mainWindow;

    public static void SetMainWindow(this Microsoft.UI.Xaml.Application app, Microsoft.UI.Xaml.Window window)
    {
        _mainWindow = window;
    }

    public static Microsoft.UI.Xaml.Window? GetMainWindow(this Microsoft.UI.Xaml.Application app)
    {
        return _mainWindow;
    }
}
