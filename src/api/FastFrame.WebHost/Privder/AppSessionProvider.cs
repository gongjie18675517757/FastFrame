using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Interface;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Privder
{
    public class AppSessionProvider(IHttpContextAccessor httpContextAccessor,
                                    IMemoryCache memoryCache,
                                    IHostEnvironment hostEnvironment,
                                    ITenantContext tenantContext) : IApplicationSession
    {
        private Tenant tenant;

        public ICurrUser CurrUser { get; private set; }

        public string Tenant_Id => tenantContext?.TenantId ?? tenant?.Tenant_Id;

        public string ApplicationRootPath => hostEnvironment.IsProduction() ?
                    hostEnvironment?.ContentRootPath ?? AppDomain.CurrentDomain.BaseDirectory :
                    AppDomain.CurrentDomain.BaseDirectory;

        private static readonly string[] stringArray = ["X-ORIGINAL-HOST", "Origin", "Referer"];

        private bool TryGetHeaderValue(string[] headerNames, out string host)
        {
            host = string.Empty;
            foreach (var headerName in headerNames)
            {
                if (httpContextAccessor.HttpContext.Request.Headers.TryGetValue(headerName, out var sv) && sv.Count != 0)
                {
                    var arr = sv.ToArray();
                    host = arr.FirstOrDefault();
                    return true;
                }
            }
            return false;
        }

        private string GetHost()
        {
            if (!TryGetHeaderValue(stringArray, out var host))
                host = httpContextAccessor.HttpContext.Request.Host.Value;
            return host;
        }

        public void Login(ICurrUser currUser)
        {
            var base64 = currUser.ToJson().ToBase64();

            httpContextAccessor.HttpContext.Response.Headers.Append(ConstValuePool.Token_Name, base64);
            httpContextAccessor.HttpContext.Response.Cookies.Delete(ConstValuePool.Token_Name);
            httpContextAccessor.HttpContext.Response.Cookies.Append(ConstValuePool.Token_Name, base64, new CookieOptions()
            {
                Expires = new DateTimeOffset(DateTime.Now.AddDays(1)),
                HttpOnly = true,
                /*内网HTTP部署下不能强制Secure，否则Cookie会被丢弃*/
                Secure = httpContextAccessor.HttpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                //Domain = ".localhost",
                Path = "/",
            });
        }

        public void LogOut()
        {
            if (CurrUser != null)
            {
                httpContextAccessor.HttpContext.Response.Cookies.Delete(ConstValuePool.Token_Name, new CookieOptions()
                {
                    Secure = httpContextAccessor.HttpContext.Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Path = "/",
                });
                memoryCache.Remove(MakeIdentityCacheKey(CurrUser.ToKen));
                httpContextAccessor.HttpContext.RequestServices.GetService<IIdentityManager>().SetTokenFailure(CurrUser.ToKen);
            }
        }

        public void RefreshIdentity()
        {
            httpContextAccessor.HttpContext.RequestServices.GetService<IIdentityManager>().RefreshToken(CurrUser.ToKen);
            Login(CurrUser);
        }

        private string GetIdentity()
        {
            var request = httpContextAccessor.HttpContext.Request;
            var identity = string.Empty;
            if (request.Headers.TryGetValue(ConstValuePool.Token_Name, out var headerValue))
                identity = headerValue.First();
            if (identity.IsNullOrWhiteSpace() && request.Cookies.TryGetValue(ConstValuePool.Token_Name, out var cookieValue))
                identity = cookieValue;
            return identity;
        }

        /// <summary>
        /// 令牌校验通过结果的进程内缓存时长
        /// </summary>
        private static readonly TimeSpan IdentityCacheExpiration = TimeSpan.FromSeconds(30);

        private string MakeIdentityCacheKey(string token)
        {
            return $"identity_ok:{token}:{GetIPAddress()}";
        }

        /// <summary>
        /// 获取当前连接的IP
        /// </summary>
        /// <returns></returns>
        public IPAddress GetIPAddress()
        {
            return httpContextAccessor?.HttpContext?.Connection?.RemoteIpAddress;
        }

        public async Task InitAsync()
        {
            var identity = GetIdentity();
            if (!identity.IsNullOrWhiteSpace())
            {
                var curr = identity.FromBase64().ToObject<CurrUser>();
                if (curr != null)
                {
                    /*令牌校验结果做30秒进程内缓存，避免每个请求查一次库*/
                    var cache_key = MakeIdentityCacheKey(curr.ToKen);
                    if (memoryCache.TryGetValue(cache_key, out _))
                        CurrUser = curr;
                    else if (await httpContextAccessor.HttpContext.RequestServices.GetService<IIdentityManager>().ExistsTokenAsync(curr.ToKen, GetIPAddress()))
                    {
                        memoryCache.Set(cache_key, true, IdentityCacheExpiration);
                        CurrUser = curr;
                    }
                }
            }

            var host = GetHost();

            if (memoryCache.TryGetValue<Tenant[]>(ConstValuePool.CacheTenant, out var tenants) &&
                memoryCache.TryGetValue<TenantHost[]>(ConstValuePool.CacheTenantHost, out var tenantHosts))
            {
                var tenantHost = tenantHosts.FirstOrDefault(v => v.Host == host);
                tenantHost ??= tenantHosts.FirstOrDefault(v => v.Host == "*");
                tenant = tenants.FirstOrDefault(v => v.Id == tenantHost?.Id) ?? tenants.FirstOrDefault(v => v.UrlMark == "*");
            }
            else
            {
                tenant = new Tenant();
            }

            /*租户上下文由会话统一填充，非HTTP场景可通过Push/Set显式指定*/
            tenantContext?.Set(tenant?.Tenant_Id);
        }
    }
}