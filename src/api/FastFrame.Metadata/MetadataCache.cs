using FastFrame.Infrastructure.Module;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Concurrent;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 元数据缓存(键含模块与租户)
    /// </summary>
    public class MetadataCache(IMemoryCache memoryCache)
    {
        private static readonly TimeSpan Expiration = TimeSpan.FromMinutes(30);

        private static readonly ConcurrentDictionary<string, byte> keys = new();

        /// <summary>
        /// 缓存键
        /// </summary>
        public static string BuildKey(string moduleName, string tenantId, bool overlayEnabled)
            => $"phase2:meta:{(overlayEnabled ? "overlay" : "base")}:{moduleName}:{tenantId}";

        public bool TryGet(string key, out ModuleStruct module)
        {
            return memoryCache.TryGetValue(key, out module) && module != null;
        }

        public void Set(string key, ModuleStruct module)
        {
            memoryCache.Set(key, module, Expiration);
            keys.TryAdd(key, 0);
        }

        /// <summary>
        /// 失效指定模块(所有租户/开关组合)
        /// </summary>
        public void Invalidate(string moduleName)
        {
            var modulePrefix = $":{moduleName}:";
            foreach (var key in keys.Keys)
            {
                if (key.Contains(modulePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    memoryCache.Remove(key);
                    keys.TryRemove(key, out _);
                }
            }
        }

        /// <summary>
        /// 全部失效
        /// </summary>
        public void InvalidateAll()
        {
            foreach (var key in keys.Keys)
                memoryCache.Remove(key);
            keys.Clear();
        }
    }
}
