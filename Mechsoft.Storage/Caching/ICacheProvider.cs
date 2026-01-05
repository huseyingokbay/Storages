using System;

namespace Mechsoft.Storage.Caching
{
    /// <summary>
    /// Cache provider interface for storage manager
    /// </summary>
    public interface ICacheProvider
    {
        /// <summary>
        /// Gets item from cache
        /// </summary>
        T Get<T>(string key);

        /// <summary>
        /// Sets item in cache
        /// </summary>
        void Set<T>(string key, T value, TimeSpan? expiration = null);

        /// <summary>
        /// Removes item from cache
        /// </summary>
        void Remove(string key);

        /// <summary>
        /// Removes items starting with prefix
        /// </summary>
        void RemoveByPrefix(string prefix);

        /// <summary>
        /// Clears all cache
        /// </summary>
        void Clear();
    }
}
