using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Cache;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Lock;
using Microsoft.Extensions.Configuration;
using System;
using System.Threading.Tasks;

namespace FastFrame.Infrastructure.Cache
{

    public class CacheProvider : ICacheProvider
    {
        private readonly StackExchange.Redis.ConnectionMultiplexer redisClient;
        private readonly int defaultDatabase;
        private readonly string prefix;
        private readonly ITenantContext tenantContext;
        private readonly bool tenantNamespaceEnabled;

        public CacheProvider(StackExchange.Redis.ConnectionMultiplexer redisClient,
                             ITenantContext tenantContext,
                             IConfiguration configuration)
        {
            this.redisClient = redisClient;
            var configurationOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisClient.Configuration);
            defaultDatabase = configurationOptions.DefaultDatabase ?? -1;
            prefix = configurationOptions.ChannelPrefix;
            this.tenantContext = tenantContext;
            tenantNamespaceEnabled = string.Equals(configuration?["Feature:TenantNamespace"], "true", StringComparison.OrdinalIgnoreCase);
        }


        public static T ConvertValue<T>(StackExchange.Redis.RedisValue value)
        {
            if (!value.HasValue)
                return default;

            return value.ToString().ToObject<T>();
        }

        public static string ConvertKey(string key, string prefix)
        {
            if (prefix.IsNullOrWhiteSpace())
                return key;

            return $"{prefix}{key}";
        }

        private string ConvertKey(string key)
        {
            var converted = ConvertKey(key, prefix);

            /*租户命名空间隔离：关闭时保持原有行为*/
            if (!tenantNamespaceEnabled)
                return converted;

            var tenantId = tenantContext?.TenantId;
            return $"{(tenantId.IsNullOrWhiteSpace() ? "global" : tenantId)}:{converted}";
        }



        private StackExchange.Redis.IDatabase GetDatabase()
        {
            return redisClient.GetDatabase(defaultDatabase);
        }

        public Task DelAsync(string key)
        {

            return GetDatabase().KeyDeleteAsync(ConvertKey(key));
        }

        public async Task<T> GetAsync<T>(string key)
        {
            var value = await GetDatabase().StringGetAsync(ConvertKey(key));
            return ConvertValue<T>(value);
        }

        public async Task<T> HGetAsync<T>(string key, string field)
        {
            try
            {
                var value = await GetDatabase().HashGetAsync(ConvertKey(key), field);
                return ConvertValue<T>(value);
            }
            catch (Exception)
            {
                return default;
            }
        }

        public async Task HSetAsync<T>(string key, string field, T val, TimeSpan? expire)
        {
            await GetDatabase().HashSetAsync(ConvertKey(key), field, val.ToJson());
        }

        public async Task SetAsync<T>(string key, T val, TimeSpan? expire)
        {
            await GetDatabase().StringSetAsync(ConvertKey(key), val?.ToJson(), expire);
        }

        /// <summary>
        /// 添加到列表末尾
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param>
        /// <param name="val"></param>
        /// <returns></returns>
        public async Task ListPushAsync<T>(string key, T val)
        {
            await GetDatabase().ListRightPushAsync(ConvertKey(key), val?.ToJson());
        }

        /// <summary>
        /// 获取列表长度
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        public async Task<long> ListLengthAsync(string key)
        {
            return await GetDatabase().ListLengthAsync(ConvertKey(key));
        }

        /// <summary>
        /// 从列头移除一条
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="key"></param> 
        /// <returns></returns>
        public async Task<T> ListPopAsync<T>(string key)
        {
            var database = GetDatabase();
            key = ConvertKey(key);

            var len = await database.ListLengthAsync(key);
            if (len == 0)
                return default;


           

            var value = await database.ListLeftPopAsync(key);
            return ConvertValue<T>(value);
        }
    }
}