using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Mechsoft.Storage.Caching
{
    /// <summary>
    /// Simple in-memory cache provider implementation
    /// </summary>
    public class MemoryCacheProvider : ICacheProvider
    {
        private class CacheItem
        {
            public object Value { get; set; }
            public DateTime? Expiration { get; set; }
            public bool IsExpired => Expiration.HasValue && DateTime.Now > Expiration.Value;
        }

        private readonly ConcurrentDictionary<string, CacheItem> _cache = new ConcurrentDictionary<string, CacheItem>();

        public T Get<T>(string key)
        {
            if (_cache.TryGetValue(key, out var item))
            {
                if (item.IsExpired)
                {
                    Remove(key);
                    return default;
                }
                return (T)item.Value;
            }
            return default;
        }

        public void Set<T>(string key, T value, TimeSpan? expiration = null)
        {
            var item = new CacheItem
            {
                Value = value,
                Expiration = expiration.HasValue ? DateTime.Now.Add(expiration.Value) : (DateTime?)null
            };
            _cache.AddOrUpdate(key, item, (k, v) => item);
        }

        public void Remove(string key)
        {
            _cache.TryRemove(key, out _);
        }

        public void RemoveByPrefix(string prefix)
        {
            var keysToRemove = _cache.Keys.Where(k => k.StartsWith(prefix)).ToList();
            foreach (var key in keysToRemove)
            {
                Remove(key);
            }
        }

        public void Clear()
        {
            _cache.Clear();
        }
    }
}
