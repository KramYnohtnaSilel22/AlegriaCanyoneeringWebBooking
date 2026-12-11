using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;

namespace AlegriaCanyoneeringWebBooking
{
    public interface IAppCacheService
    {
        Task<(T Value, bool FromCache)> GetOrCreateAsync<T>(
            string key,
            TimeSpan absoluteExpiration,
            Func<Task<T>> factory,
            bool bypassCache = false);

        void Remove(string key);
        void InvalidateDashboard();
        void InvalidateNationalities();
        void InvalidateOperators();
    }

    public static class CacheKeys
    {
        public const string DashboardData = "alegria:dashboard:data";
        public const string ForeignNationalities = "alegria:nationalities:foreign";
        public const string OperatorsDropdown = "alegria:operators:dropdown";
    }

    public sealed class AppCacheService : IAppCacheService
    {
        private readonly IMemoryCache _memoryCache;
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        public AppCacheService(IMemoryCache memoryCache)
        {
            _memoryCache = memoryCache;
        }

        public async Task<(T Value, bool FromCache)> GetOrCreateAsync<T>(
            string key,
            TimeSpan absoluteExpiration,
            Func<Task<T>> factory,
            bool bypassCache = false)
        {
            if (!bypassCache && _memoryCache.TryGetValue(key, out T? cached) && cached is not null)
            {
                return (cached, true);
            }

            var keyLock = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await keyLock.WaitAsync();
            try
            {
                if (!bypassCache && _memoryCache.TryGetValue(key, out cached) && cached is not null)
                {
                    return (cached, true);
                }

                var fresh = await factory();

                var options = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = absoluteExpiration,
                    Priority = CacheItemPriority.High
                };
                _memoryCache.Set(key, fresh, options);

                return (fresh, false);
            }
            finally
            {
                keyLock.Release();
            }
        }

        public void Remove(string key)
        {
            _memoryCache.Remove(key);
        }

        public void InvalidateDashboard() => _memoryCache.Remove(CacheKeys.DashboardData);
        public void InvalidateNationalities() => _memoryCache.Remove(CacheKeys.ForeignNationalities);
        public void InvalidateOperators() => _memoryCache.Remove(CacheKeys.OperatorsDropdown);
    }
}
