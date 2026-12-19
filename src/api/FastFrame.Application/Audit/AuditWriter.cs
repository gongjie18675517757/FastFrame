using FastFrame.Database;
using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Audit;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FastFrame.Application.Audit
{
    /// <summary>
    /// 审计写入器：在业务提交完成后写入审计表
    /// </summary>
    public class AuditWriter(DataBase context) : IAuditWriter
    {
        public async Task WriteAsync(IReadOnlyCollection<AuditRecord> records)
        {
            if (records == null || records.Count == 0)
                return;

            var list = records
                .Where(v => v != null)
                .Select(v => new AuditLog
                {
                    Id = IdGenerate.NetId(),
                    ModuleName = v.ModuleName,
                    Bill_Id = v.BillId,
                    Action = v.Action,
                    FieldName = v.FieldName,
                    BeforeValue = v.BeforeValue,
                    AfterValue = v.AfterValue,
                    Operator_Id = v.OperatorId,
                    OperateTime = v.OperateTime,
                    IPAddress = v.IPAddress,
                    TraceId = v.TraceId,
                    Batch_Id = v.BatchId,
                    Tenant_Id = v.TenantId
                })
                .ToList();

            if (list.Count == 0)
                return;

            context.Set<AuditLog>().AddRange(list);
            await context.SaveChangesAsync();
        }
    }
}
