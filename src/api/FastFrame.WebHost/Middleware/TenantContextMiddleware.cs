using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Interface;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Middleware
{
    /// <summary>
    /// 填充租户上下文(必须在AppSessionInitMiddleware之后)
    /// </summary>
    public class TenantContextMiddleware(RequestDelegate next)
    {
        public async Task Invoke(HttpContext context)
        {
            var tenantContext = context.RequestServices.GetService<ITenantContext>();
            var appSession = context.RequestServices.GetService<IApplicationSession>();

            using var scope = tenantContext?.Push(appSession?.Tenant_Id);
            await next(context);
        }
    }
}
