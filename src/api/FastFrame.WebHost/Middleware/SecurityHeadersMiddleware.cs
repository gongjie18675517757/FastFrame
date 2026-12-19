using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Middleware
{
    /// <summary>
    /// 安全响应头中间件
    /// </summary>
    /// <remarks>
    /// 必须在静态文件中间件之前注册，保证 API、静态资源与 SPA 首页都带上响应头
    /// </remarks>
    public class SecurityHeadersMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        /// <summary>
        /// 是否允许被iframe嵌入
        /// </summary>
        private readonly string frameOptions = configuration.GetValue<string>("Security:FrameOptions") ?? "DENY";

        public async Task Invoke(HttpContext context)
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = frameOptions;
            headers["Referrer-Policy"] = "no-referrer";
            await next(context);
        }
    }
}
