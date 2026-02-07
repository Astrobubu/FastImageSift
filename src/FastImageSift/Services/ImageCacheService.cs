using FastImageSift.Infrastructure;
using FastImageSift.Models;

namespace FastImageSift.Services;

public class ImageCacheService : IDisposable
{
    private readonly ImageLoaderService _loader;
    private readonly LruCache<string, LoadedImage> _cache;
    private readonly SemaphoreSlim _loadSemaphore;
    private readonly HashSet<string> _loadingPaths;
    private readonly object _loadingLock = new();
    private CancellationTokenSource? _preloadCts;
    private bool _disposed;
    private int _lastDirection = 1; // 1 = forward, -1 = backward

    private const int MaxCacheItems = 50;
    private const long MaxCacheMemory = 4L * 1024 * 1024 * 1024; // 4GB
    private const int ConcurrentLoads = 3;

    public ImageCacheService(ImageLoaderService loader)
    {
        _loader = loader;
        _cache = new LruCache<string, LoadedImage>(
            MaxCacheItems,
            MaxCacheMemory,
            img => img.MemorySize
        );
        _loadSemaphore = new SemaphoreSlim(ConcurrentLoads);
        _loadingPaths = new HashSet<string>();
    }

    /// <summary>
    /// Gets an image from cache or loads it
    /// </summary>
    public async Task<LoadedImage?> GetImageAsync(string path, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGet(path, out var cached))
        {
            return cached;
        }

        return await LoadAndCacheAsync(path, cancellationToken);
    }

    /// <summary>
    /// Preloads images around the current index, biased toward travel direction
    /// </summary>
    public void PreloadAround(List<ImagePair> pairs, int currentIndex, int direction)
    {
        _lastDirection = direction;

        // Cancel any existing preload operation
        _preloadCts?.Cancel();
        _preloadCts = new CancellationTokenSource();
        var token = _preloadCts.Token;

        Task.Run(async () =>
        {
            var pathsToPreload = new List<string>();

            // Preload more in the direction of travel
            int aheadCount = direction >= 0 ? 10 : 5;
            int behindCount = direction >= 0 ? 5 : 10;

            // Preload ahead (in direction of travel)
            for (int i = 1; i <= aheadCount; i++)
            {
                int idx = direction >= 0 ? currentIndex + i : currentIndex - i;
                if (idx >= 0 && idx < pairs.Count)
                {
                    var path = pairs[idx].DisplayFile.FullPath;
                    if (!_cache.Contains(path) && !IsLoading(path))
                        pathsToPreload.Add(path);
                }
            }

            // Preload behind (opposite direction)
            for (int i = 1; i <= behindCount; i++)
            {
                int idx = direction >= 0 ? currentIndex - i : currentIndex + i;
                if (idx >= 0 && idx < pairs.Count)
                {
                    var path = pairs[idx].DisplayFile.FullPath;
                    if (!_cache.Contains(path) && !IsLoading(path))
                        pathsToPreload.Add(path);
                }
            }

            // Load in parallel
            var tasks = pathsToPreload.Select(async path =>
            {
                if (token.IsCancellationRequested) return;
                await LoadAndCacheAsync(path, token);
            });

            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    private bool IsLoading(string path)
    {
        lock (_loadingLock)
        {
            return _loadingPaths.Contains(path);
        }
    }

    private void SetLoading(string path, bool loading)
    {
        lock (_loadingLock)
        {
            if (loading)
                _loadingPaths.Add(path);
            else
                _loadingPaths.Remove(path);
        }
    }

    private async Task<LoadedImage?> LoadAndCacheAsync(string path, CancellationToken cancellationToken)
    {
        if (_cache.TryGet(path, out var cached))
            return cached;

        if (IsLoading(path))
        {
            while (IsLoading(path) && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(5, cancellationToken);
            }
            _cache.TryGet(path, out cached);
            return cached;
        }

        SetLoading(path, true);
        try
        {
            await _loadSemaphore.WaitAsync(cancellationToken);
            try
            {
                if (_cache.TryGet(path, out cached))
                    return cached;

                var image = await _loader.LoadImageAsync(path, cancellationToken);
                if (image != null)
                {
                    _cache.Add(path, image);
                }
                return image;
            }
            finally
            {
                _loadSemaphore.Release();
            }
        }
        finally
        {
            SetLoading(path, false);
        }
    }

    public void Invalidate(string path)
    {
        _cache.Remove(path);
    }

    public void Clear()
    {
        _preloadCts?.Cancel();
        _cache.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _preloadCts?.Cancel();
        _preloadCts?.Dispose();
        _loadSemaphore.Dispose();
        _cache.Dispose();
    }
}
