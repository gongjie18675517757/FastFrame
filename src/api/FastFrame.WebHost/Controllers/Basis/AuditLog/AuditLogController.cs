using FastFrame.Application;
using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.Permission;
using FastFrame.Repository;
using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Controllers.Basis
{
    /// <summary>
    /// 业务数据变更审计查询(只读)
    /// </summary>
    [ApiController]
    [Route("api/[controller]/[action]")]
    public class AuditLogController(IRepository<AuditLog> repository, IApplicationSession appSession) : ControllerBase
    {
        /// <summary>
        /// 审计列表
        /// </summary>
        /// <param name="module">模块名</param>
        /// <param name="billId">单据ID</param>
        /// <param name="page_index">页码</param>
        /// <param name="page_size">每页数量</param>
        /// <returns></returns>
        [HttpGet]
        [Permission("List", "审计查询")]
        public async Task<IPageList<AuditLog>> List(string module, string billId, int page_index = 1, int page_size = 20)
        {
            IQueryable<AuditLog> query = repository.Queryable;

            /*审计表不实现IHasTenant，这里显式按当前租户隔离；根租户保持全量可见*/
            var tenantId = appSession?.Tenant_Id;
            if (!tenantId.IsNullOrWhiteSpace())
                query = query.Where(v => v.Tenant_Id == tenantId);

            if (!string.IsNullOrWhiteSpace(module))
                query = query.Where(v => v.ModuleName == module);

            if (!string.IsNullOrWhiteSpace(billId))
                query = query.Where(v => v.Bill_Id == billId);

            query = query.OrderByDescending(v => v.OperateTime);

            return await query.PageListAsync(new Pagination<AuditLog>
            {
                PageIndex = page_index,
                PageSize = page_size
            });
        }
    }
}
