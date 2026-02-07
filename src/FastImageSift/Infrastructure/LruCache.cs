using System.Collections.Concurrent;

namespace FastImageSift.Infrastructure;

public class LruCache<TKey, TValue> : IDisposable where TKey : notnull
{
    private readonly int _maxItems;
    private readonly long _maxMemoryBytes;
    private readonly Func<TValue, long> _sizeCalculator;
    private readonly ConcurrentDictionary<TKey, LinkedListNode<CacheEntry>> _cache;
    private readonly LinkedList<CacheEntry> _lruList;
    private readonly object _lock = new();
    private long _currentMemoryUsage;
    private bool _disposed;

    private class CacheEntry
    {
        public TKey Key { get; }
        public TValue Value { get; }
        public long Size { get; }

        public CacheEntry(TKey key, TValue value, long size)
        {
            Key = key;
            Value = value;
            Size = size;
        }
    }

    public LruCache(int maxItems, long maxMemoryBytes, Func<TValue, long> sizeCalculator)
    {
        _maxItems = maxItems;
        _maxMemoryBytes = maxMemoryBytes;
        _sizeCalculator = sizeCalculator;
        _cache = new ConcurrentDictionary<TKey, LinkedListNode<CacheEntry>>();
        _lruList = new LinkedList<CacheEntry>();
    }

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _cache.Count;
            }
        }
    }

    public long MemoryUsage
    {
        get
        {
            lock (_lock)
            {
                return _currentMemoryUsage;
            }
        }
    }

    public bool TryGet(TKey key, out TValue? value)
    {
        lock (_lock)
        {
            if (_cache.TryGetValue(key, out var node))
            {
                // Move to front (most recently used)
                _lruList.Remove(node);
                _lruList.AddFirst(node);
                value = node.Value.Value;
                return true;
            }

            value = default;
            return false;
        }
    }

    public void Add(TKey key, TValue value)
    {
        var size = _sizeCalculator(value);

        lock (_lock)
        {
            // If key exists, remove old entry first
            if (_cache.TryGetValue(key, out var existingNode))
            {
                _lruList.Remove(existingNode);
                _currentMemoryUsage -= existingNode.Value.Size;
                _cache.TryRemove(key, out _);

                // Dispose old value if disposable
                if (existingNode.Value.Value is IDisposable disposable)
                    disposable.Dispose();
            }

            // Evict until we have room
            while ((_cache.Count >= _maxItems || _currentMemoryUsage + size > _maxMemoryBytes) && _lruList.Last != null)
            {
                EvictOldest();
            }

            // Add new entry
            var entry = new CacheEntry(key, value, size);
            var node = new LinkedListNode<CacheEntry>(entry);
            _lruList.AddFirst(node);
            _cache[key] = node;
            _currentMemoryUsage += size;
        }
    }

    public bool Contains(TKey key)
    {
        lock (_lock)
        {
            return _cache.ContainsKey(key);
        }
    }

    public void Remove(TKey key)
    {
        lock (_lock)
        {
            if (_cache.TryRemove(key, out var node))
            {
                _lruList.Remove(node);
                _currentMemoryUsage -= node.Value.Size;

                if (node.Value.Value is IDisposable disposable)
                    disposable.Dispose();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            foreach (var node in _lruList)
            {
                if (node.Value is IDisposable disposable)
                    disposable.Dispose();
            }

            _cache.Clear();
            _lruList.Clear();
            _currentMemoryUsage = 0;
        }
    }

    private void EvictOldest()
    {
        var lastNode = _lruList.Last;
        if (lastNode == null) return;

        _lruList.RemoveLast();
        _cache.TryRemove(lastNode.Value.Key, out _);
        _currentMemoryUsage -= lastNode.Value.Size;

        if (lastNode.Value.Value is IDisposable disposable)
            disposable.Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Clear();
    }
}
