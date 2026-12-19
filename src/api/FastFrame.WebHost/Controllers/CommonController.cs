using FastFrame.Application;
using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Module;
using FastFrame.Infrastructure.RSAOperate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Text;

namespace FastFrame.WebHost.Controllers
{
    [AllowAnonymous]
    public class CommonController(IModuleExportProvider moduleExportProvider, RSAProvider rsaProvider, IConfiguration configuration) : BaseController
    {
        private readonly IModuleExportProvider moduleExportProvider = moduleExportProvider;
        private readonly RSAProvider rsaProvider = rsaProvider;
        private readonly IConfiguration configuration = configuration;

        /// <summary>
        /// 生成ID
        /// </summary> 
        [HttpGet]
        public IEnumerable<string> Get(int count = 1)
        {
            count = Math.Clamp(count, 1, 100);
            return Enumerable.Range(1, count).Select(x => IdGenerate.NetId());
        }

        /// <summary>
        /// 获取模块结构
        /// </summary>
        /// <param name="typeName"></param>
        /// <returns></returns>
        [HttpGet("{typeName}")]
        public ActionResult<ModuleStruct> ModuleStruts(string typeName)
        {
            var module = moduleExportProvider.GetModuleStruts(typeName);
            if (module == null)
                return (ModuleStruct)null;

            /*版本化开关关闭时保持原行为：不写ETag、不处理If-None-Match*/
            if (!configuration.GetValue("Feature:MetaVersioning", true) || string.IsNullOrWhiteSpace(module.Version))
                return module;

            var etag = $"\"{module.Version}\"";
            Response.Headers.ETag = etag;

            var ifNoneMatch = Request.Headers.IfNoneMatch;
            if (ifNoneMatch.Count > 0 && ifNoneMatch.Any(v => IsETagMatch(v, module.Version)))
                return new StatusCodeResult(StatusCodes.Status304NotModified);

            return module;
        }

        /// <summary>
        /// 判断If-None-Match是否命中
        /// </summary>
        private static bool IsETagMatch(string value, string version)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var tag = value.Trim();
            if (tag == "*")
                return true;

            if (tag.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
                tag = tag[2..];

            return tag.Trim('"').Equals(version, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 需要审核的模块
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public IEnumerable<KeyValuePair<string, string>> HaveCheckModuleList()
        {
            return moduleExportProvider.HaveCheckModuleList();
        }

        /// <summary>
        /// 需要编码的模块
        /// </summary>
        /// <returns></returns>
        [HttpGet]
        public IEnumerable<KeyValuePair<string, string>> HaveNumberModuleList()
        {
            return moduleExportProvider.HaveNumberModuleList();
        }

        [AllowAnonymous]
        [HttpGet]
        public string GetPublicKey()
        {
            return rsaProvider.PublicKey;
        }


#if DEBUG
        [AllowAnonymous]
        [HttpGet]
        public async Task TestLock()
        {
            await Request.HttpContext.RequestServices.GetService<TestLockMethodService>().TestInvoke();
        } 
        
        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> TestPaginationFromJson([FromForm] string input)
        {
            await Task.Yield();
            var pagination = Pagination<User>.FromJson(input);
            return Ok(pagination);
        }

        //[AllowAnonymous]
        //[HttpGet]
        //public async Task<IActionResult> Test(string input)
        //{
        //    await Task.CompletedTask;
        //    var users = Request.HttpContext.RequestServices.GetService<Database.DataBase>().Set<User>().Where(v => true);
        //    IQueryable<string> filter = Request.HttpContext.RequestServices.GetService<Database.DataBase>().Set<DeptMember>().Where(v => true).Select(v => v.User_Id);


        //    //var field_experssion = ExpressionClosureFactory.ParseLambda<User, string>("Id");

        //    //var method = typeof(Queryable)
        //    //    .GetMethods()
        //    //    .Where(v => v.Name == "Contains")
        //    //    .Where(v => v.GetParameters().Length == 2)
        //    //    .FirstOrDefault()
        //    //    ?.MakeGenericMethod(typeof(string));

        //    //var left = ExpressionClosureFactory.GetField(filter);
        //    //var methodCallExpression = Expression.Call(method, left, field_experssion.Body);

        //    //var lambdaExpression = Expression.Lambda<Func<User, bool>>(methodCallExpression, field_experssion.Parameters);
        //    //var x = await users.Where(lambdaExpression).ToListAsync();

        //    var xx = ExpressionClosureFactory.BuildContainsExpression<User, string>("Id", filter);
        //    var x = await users.Where(xx).ToListAsync();
        //    return Ok();
        //}

        //[AllowAnonymous]
        //[HttpGet]
        //public async Task<IActionResult> Test2(string input)
        //{
        //    await Task.CompletedTask;
        //    var users = Request.HttpContext.RequestServices.GetService<Database.DataBase>().Set<User>().Where(v => true);
        //    IQueryable<DeptMember> filter = Request.HttpContext.RequestServices.GetService<Database.DataBase>().Set<DeptMember>().Where(v => true);


        //    //Expression<Func<User, bool>> expression = v => filter.Any(x => x.User_Id == v.Id);

        //    //var user_field_experssion = ExpressionClosureFactory.ParseLambda<User, string>("Id");
        //    //var dept_member_field_experssion = ExpressionClosureFactory.ParseLambda<DeptMember, string>(v=>v.User_Id);

        //    //var method = typeof(Queryable)
        //    //    .GetMethods()
        //    //    .Where(v => v.Name == "Any")
        //    //    .Where(v => v.GetParameters().Length == 2)
        //    //    .FirstOrDefault()
        //    //    ?.MakeGenericMethod(typeof(DeptMember));

        //    //var equalExpression = Expression.Equal(user_field_experssion.Body, dept_member_field_experssion.Body);
        //    //var equalExpression2 = Expression.Lambda<Func<DeptMember, bool>>(equalExpression, dept_member_field_experssion.Parameters);

        //    //var left = ExpressionClosureFactory.GetField(filter);
        //    //var methodCallExpression = Expression.Call(method, left, equalExpression2);

        //    //var lambdaExpression = Expression.Lambda<Func<User, bool>>(methodCallExpression, user_field_experssion.Parameters);
        //    //var x = await users.Where(lambdaExpression).ToListAsync();




        //    var lambdaExpression = ExpressionClosureFactory.BuildAnyExpression<User, DeptMember, string>(v => v.Id, v => v.User_Id, filter);
        //    var lambdaExpression2 = ExpressionClosureFactory.BuildAnyExpression<User, DeptMember, string>("Id", "User_Id", filter);
        //    var x = await users.Where(lambdaExpression).ToListAsync();
        //    var x2 = await users.Where(lambdaExpression2).ToListAsync();


        //    return Ok();
        //}
#endif
    } 
     

}
