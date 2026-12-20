using FastFrame.Infrastructure.Interface;
using Hangfire;
using Hangfire.Dashboard;
using Microsoft.Extensions.DependencyInjection;

namespace FastFrame.WebHost.Middleware
{
    /// <summary>
    /// Hangfire面板授权过滤器：仅管理员可访问
    /// </summary>
    public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            var curr = context.GetHttpContext()?.RequestServices?.GetService<IApplicationSession>()?.CurrUser;
            return curr?.IsAdmin == true;
        }
    }
}
