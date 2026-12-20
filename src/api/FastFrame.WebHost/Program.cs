global using AspectCore.Extensions.DependencyInjection;
using FastFrame.Application;
using FastFrame.Application.Audit;
using FastFrame.Application.ExcelExport;
using FastFrame.Application.ExcelImport;
using FastFrame.Application.Validation;
using FastFrame.Entity;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Audit;
using FastFrame.Infrastructure.Cache;
using FastFrame.Infrastructure.Client;
using FastFrame.Infrastructure.EventBus;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.IntervalWork;
using FastFrame.Infrastructure.Lock;
using FastFrame.Infrastructure.MessageQueue;
using FastFrame.Infrastructure.Module;
using FastFrame.Infrastructure.Permission;
using FastFrame.Infrastructure.Resource;
using FastFrame.Infrastructure.RSAOperate;
using FastFrame.Metadata;
using FastFrame.Repository;
using FastFrame.WebHost.Hubs;
using FastFrame.WebHost.Middleware;
using FastFrame.WebHost.Privder;
using Hangfire;
using Hangfire.Redis.StackExchange;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
#if DEBUG
using Microsoft.OpenApi;
#endif
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

#region .NET5的写法 
//namespace FastFrame.WebHost
//{
//    public class Program
//    {
//        public static void Main(string[] args)
//        {
//            CreateHostBuilder(args).Build().Run();
//        }

//        public static IHostBuilder CreateHostBuilder(string[] args) =>
//             Host.CreateDefaultBuilder(args)
//                 /*替换成AspectCore的容器实现，性能更高*/
//                 .UseServiceProviderFactory(new ServiceContextProviderFactory())
//                 //.UseServiceProviderFactory(new DynamicProxyServiceProviderFactory())
//                 .ConfigureAppConfiguration((context, config) =>
//                  {
//                      config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
//                  })                 
//                 .ConfigureWebHostDefaults(webBuilder =>
//                   { 
//                       webBuilder.UseStartup<Startup>();
//                   });
//    } 
//} 
#endregion

#region 原Program的内容 
var builder = WebApplication.CreateBuilder(args);
/*替换成AspectCore的容器实现，性能更高*/
builder.Host.UseServiceProviderFactory(new DynamicProxyServiceProviderFactory());
builder.Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
#endregion

#region ConfigureServices 
var Configuration = builder.Configuration;
const string ConnectionName = "Local_Mysql";
var services = builder.Services;

services.Configure<CookiePolicyOptions>(options =>
{
    options.CheckConsentNeeded = context => true;
    options.MinimumSameSitePolicy = SameSiteMode.None;
});

services.Configure<IISServerOptions>(options =>
{
    options.AutomaticAuthentication = false;
});
/*请求体上限：由配置驱动，默认40MB（4倍单文件上传上限）*/
var maxRequestBodySize = Configuration.GetValue<long?>("ResourceOption:MaxRequestBodySize") ?? 41943040;
services.Configure<KestrelServerOptions>(options =>
{
    options.Limits.MaxRequestBodySize = maxRequestBodySize;
});
services.Configure<FormOptions>(x =>
{
    x.ValueLengthLimit = (int)maxRequestBodySize;
    x.MultipartBodyLengthLimit = maxRequestBodySize; // In case of multipart
});


var configurationOptions = StackExchange.Redis.ConfigurationOptions.Parse(Configuration.GetConnectionString("RedisConnection"));
var connectionMultiplexer = StackExchange.Redis.ConnectionMultiplexer.Connect(configurationOptions);
services.AddSingleton(connectionMultiplexer);


services
    .AddHangfire(configuration =>
        configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_170)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseRedisStorage(connectionMultiplexer, new RedisStorageOptions
            {
                Prefix = configurationOptions.ChannelPrefix,
                Db = configurationOptions.DefaultDatabase ?? -1,
            }));

services.AddHangfireServer();

//builder.Services.AddControllers();
static void JSONSetting(JsonSerializerSettings jsonSerializerSettings)
{
    jsonSerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;
    jsonSerializerSettings.ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver();
    jsonSerializerSettings.DateFormatString = "yyyy-MM-dd HH:mm";
    jsonSerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Include;
    jsonSerializerSettings.Converters.Add(new StringEnumConverter());
    var vm_convert = new NewtonsoftDefaultInterfaceConvert<IViewModel, DefaultViewModel>();
    jsonSerializerSettings.Converters.Add(vm_convert);
}

services
    .AddMvc(opts =>
    {
        //opts.Filters.Add<GlobalFilter>();
    })
    .AddNewtonsoftJson(options =>
    {
        JSONSetting(options.SerializerSettings);
    });

services
    .AddSignalR()
    .AddNewtonsoftJsonProtocol(options =>
    {
        JSONSetting(options.PayloadSerializerSettings);
    });

services.AddLogging(r => r.AddLog4Net());
services.AddOptions();
services.Configure<ResourceOption>(Configuration.GetSection("ResourceOption"));
services.Configure<IdentityConfig>(Configuration.GetSection("IdentityConfig"));
services.AddMemoryCache();
services.AddSession();

services
    .AddHttpContextAccessor()
    .AddDbContextPool<FastFrame.Database.DataBase>(o =>
    {
        o.EnableDetailedErrors(builder.Environment.IsDevelopment());
        o.EnableSensitiveDataLogging(builder.Environment.IsDevelopment());
        var conn_str = Configuration.GetConnectionString(ConnectionName);
        o.UseMySQL(conn_str,
                   opt =>
                    {
                        opt.CommandTimeout(60);
                    })
        .AddInterceptors(new FastFrame.Database.FmtCommandInterceptor());
    })
    .AddScoped<IModuleExportProvider, ModuleExportProvider>()
    .AddScoped<IApplicationSession, AppSessionProvider>()
    /*[phase2] service registrations*/
    .AddSingleton<ITenantContext, TenantContext>() /*[phase2-m6]*/
    .AddSingleton<MetadataCache>() /*[phase2-m2]*/
    .AddScoped<IModuleDefaultValueProvider, DefaultModuleDefaultValueProvider>() /*[phase2-m2]*/
    .AddScoped<IMetadataProvider, ReflectionMetadataProvider>() /*[phase2-m2]*/
    .AddScoped<IMetadataOverlayProvider, DbMetadataProvider>() /*[phase2-m2]*/
    .AddScoped<IMetadataResolver, MetadataResolver>() /*[phase2-m2]*/
    .AddScoped<IRuleEngine, RuleEngine>() /*[phase2-m3]*/
    .AddScoped<IAuditWriter, AuditWriter>() /*[phase2-m4]*/
    .AddScoped<IImportProvider, ExcelImportProvider>() /*[phase2-m5]*/
    .AddTransient<IApplicationInitialLifetime, ApplicationInitialProvider>()
    .AddScoped<IResourceProvider, LocalResourceProvider>()
    .AddSingleton<IModuleDesProvider>(s => new XmlModuleDesProvider(AppDomain.CurrentDomain.BaseDirectory))
    .AddScoped<IExcelExportProvider, ExcelExportProvider>()
    .AddScoped<IPermissionDefinitionContext, PermissionDefinitionContext>()
    .AddScoped<IEventBus, EventBus>()
    .AddSingleton<IClientManage, ClientMamager>()
    .AddSingleton<IClientConnection, ClientConnection>()
    .AddSingleton<ICacheProvider, CacheProvider>()
    .AddSingleton<ILockFacatory, LockFacatoryProvider>()
    .AddSingleton<IBackgroundJob, HangfireBackgroundJob>()
    .AddSingleton<MessageQueue>()
    .AddSingleton<IMessageQueue>(s => s.GetService<MessageQueue>())
    .AddSingleton<LockMethodAttribute>()
    .AddSingleton<IApplicationInitialLifetime>(v => v.GetService<MessageQueue>())
    .AddSingleton<IApplicationUnInitialLifetime>(v => v.GetService<MessageQueue>())
    .AddServices()
    .AddRepository()
    .AddRSAProvider(Configuration.GetSection("rsaConfig"))
    .AddIntervalWork(typeof(IService).Assembly, typeof(Program).Assembly, typeof(FastFrame.Infrastructure.Extension).Assembly)
    .AddMessageQueue(typeof(IService).Assembly, typeof(Program).Assembly, typeof(FastFrame.Infrastructure.Extension).Assembly);



/*添加动态代理*/
services.ConfigureDynamicProxy(config =>
{

    //config.Interceptors.AddTyped<LockMethodAttribute>(Predicates.ForService("*Service"));
});


//#if DEBUG
builder.Services.AddEndpointsApiExplorer();

var basePath = AppDomain.CurrentDomain.BaseDirectory;
var areas = typeof(Program)
       .Assembly
       .GetTypes()
       .Where(v => v.IsClass && !v.IsAbstract && typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(v))
       .Select(v => new
       {
           name = v.Namespace.Split(".", StringSplitOptions.RemoveEmptyEntries).LastOrDefault(),
           text = T4Help.GetClassSummary(v, basePath)
       })
       .GroupBy(v => v.name)
       .Select(v => v.FirstOrDefault())
       .ToArray();

#if DEBUG
services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "接口文档",
        Version = "v1",
        Description = "测试 webapi"
    });



    var xmlPath = Path.Combine(basePath, "FastFrame.WebHost.xml");
    options.IncludeXmlComments(xmlPath);
    xmlPath = Path.Combine(basePath, "FastFrame.Infrastructure.xml");
    options.IncludeXmlComments(xmlPath);
    xmlPath = Path.Combine(basePath, "FastFrame.Entity.xml");
    options.IncludeXmlComments(xmlPath);
    xmlPath = Path.Combine(basePath, "FastFrame.Application.xml");
    options.IncludeXmlComments(xmlPath);


    options.UseInlineDefinitionsForEnums();

    foreach (var item in areas)
    {
        options.SwaggerDoc(item.name, new Microsoft.OpenApi.OpenApiInfo
        {
            Title = item.text,
            Version = "v1",
            Description = item.text
        });
    }

    options.DocInclusionPredicate((docName, apiDescription) =>
    {
        if (apiDescription.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor caDescriptor)
        {
            var area = caDescriptor.ControllerTypeInfo.Namespace.Split(".", StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            return docName == area || !areas.Any(v => v.name == docName);
        }

        return true;
    });

    options.AddSecurityDefinition(ConstValuePool.Token_Name, new OpenApiSecurityScheme
    {
        Description = "登录后返回的token",
        Name = ConstValuePool.Token_Name,
        In = ParameterLocation.Header,
        Scheme = "Scheme",
        Type = SecuritySchemeType.ApiKey,

    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement() {
        {
            new OpenApiSecuritySchemeReference(ConstValuePool.Token_Name, document),
            []
        }
    });
});
#endif
#endregion

#region Configure 
var app = builder.Build();
var env = app.Environment;
var applicationLifetime = app.Lifetime;

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

/*安全响应头：必须早于静态文件，保证静态资源与SPA首页都带头*/
app.UseMiddleware<SecurityHeadersMiddleware>();

/*非开发环境启用HSTS*/
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

/*HTTPS强制跳转：TLS常在上游网关终止，默认关闭，按部署情况开启*/
if (Configuration.GetValue<bool>("Security:EnforceHttps"))
{
    app.UseHttpsRedirection();
}

#if DEBUG
/*注册swagger*/
app.UseSwagger();
//app.UseSwaggerUI(c =>
//{
//    c.SwaggerEndpoint("/swagger/v1/swagger.json", "MsSystem API V1");
//    c.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);

//    foreach (var item in areas)
//        c.SwaggerEndpoint($"/swagger/{item}/swagger.json", item);
//});
//#endif

app.UseRewriter(new RewriteOptions().AddRewrite("swagger/index.html", "index.html", false));
app.UseRewriter(new RewriteOptions().AddRewrite("swagger", "index.html", false));
#endif



/*使用静态文件*/
var defaultFilesOptions = new DefaultFilesOptions();
defaultFilesOptions.DefaultFileNames.Add("index.html");
app.UseDefaultFiles(defaultFilesOptions);
app.UseStaticFiles();



/*记录接口请求时间*/
app.UseMiddleware<InvodeTimeMiddleware>();

/*使用Session*/
app.UseSession();

/*初始化应用会话状态*/
app.UseMiddleware<AppSessionInitMiddleware>();

/*[phase2-m6] 填充租户上下文(必须在会话初始化之后)*/
app.UseMiddleware<TenantContextMiddleware>();

/*创建文件目录用于上传文件*/
var root_dir = new DirectoryInfo(Configuration.GetSection("ResourceOption:BasePath").Value);
if (!root_dir.Exists)
    root_dir.Create();

app.MapGet("/a/b/{c}", (int c) =>
{
    return Enumerable.Range(0, c);
});

/*处理资源文件*/
app.UseMiddleware<ResourceMiddleware>();

/*将资源暴露出去*/
var inlineFileExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".ico", ".avif", ".pdf"
};
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(root_dir.FullName),
    RequestPath = "/files",
    ServeUnknownFileTypes = true,
    DefaultContentType = "application/octet-stream",
    HttpsCompression = Microsoft.AspNetCore.Http.Features.HttpsCompressionMode.Default,
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        /*非内联白名单的类型一律强制下载，避免同源执行脚本*/
        if (!inlineFileExtensions.Contains(Path.GetExtension(ctx.File.Name)))
            ctx.Context.Response.Headers.ContentDisposition = "attachment; filename*=UTF-8''" + Uri.EscapeDataString(ctx.File.Name);
    }
});

/*异步处理中间件*/
app.UseMiddleware<ExceptionMiddleware>();

/*注册路由*/
app.UseRouting();

/*授权验证中间件*/
app.UseMiddleware<AuthorizationMiddleware>();

/*权限验证中间件*/
app.UseMiddleware<PermissionMiddleware>();

/*注册终结点*/
app.MapHub<MessageHub>("/hub/message");
app.MapControllers();
app.MapHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new HangfireDashboardAuthorizationFilter()]
});

/*SPA回退：深链刷新返回index.html，后端路径保持404*/
app.MapFallback("/api/{**slug}", () => Results.StatusCode(404));
app.MapFallback("/hub/{**slug}", () => Results.StatusCode(404));
app.MapFallback("/files/{**slug}", () => Results.StatusCode(404));
app.MapFallbackToFile("index.html");



//app.UseEndpoints(endpoints =>
//{
//    endpoints.MapHub<MessageHub>("/hub/message");
//    endpoints.MapControllers();
//    endpoints.MapHangfireDashboard();


//    //endpoints.MapControllerRoute(
//    //    name: "default",
//    //    pattern: "{controller=Home}/{action=Index}/{id?}");
//});

var logger = app.Services.GetService<ILogger<Program>>();

applicationLifetime.ApplicationStarted.Register(async () =>
{
    logger.LogInformation("ApplicationStarted");
    logger.LogWarning("ApplicationStarted");
    logger.LogDebug("ApplicationStarted");
    logger.LogError("ApplicationStarted");
    logger.LogTrace("ApplicationStarted");
    logger.LogCritical("ApplicationStarted");

    /*初始化应用*/
    var applicationInitialProviders = app.Services.GetServices<IApplicationInitialLifetime>();
    foreach (var applicationInitialProvider in applicationInitialProviders)
        await applicationInitialProvider.InitialAsync();

    //BackgroundJob.Enqueue(() => Console.WriteLine(DateTime.Now));
    //var v1 = Infrastructure.Extension.ToObject<int>("1");
    //var v2 = Infrastructure.Extension.ToObject<bool>("true");
    //RecurringJob.AddOrUpdate(() => Console.WriteLine($"{v1} {v2}"), Cron.Minutely);

});

applicationLifetime.ApplicationStopping.Register(async () =>
{
    logger.LogInformation("ApplicationStopping");

    /*处理应用关闭时事件*/
    var applicationInitialProviders = app.Services.GetServices<IApplicationUnInitialLifetime>();
    foreach (var applicationInitialProvider in applicationInitialProviders)
    {
        await applicationInitialProvider.UnInitialAsync();
    }

    /*关闭redis*/
    await app.Services.GetService<StackExchange.Redis.ConnectionMultiplexer>().CloseAsync();
});

applicationLifetime.ApplicationStopped.Register(() =>
{
    logger.LogInformation("ApplicationStopped");
});
#endregion

app.Run();