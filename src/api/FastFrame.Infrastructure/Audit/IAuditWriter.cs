using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FastFrame.Infrastructure.Audit
{
    /// <summary>
    /// 审计记录(字段级)
    /// </summary>
    public class AuditRecord
    {
        public string ModuleName { get; set; }

        public string BillId { get; set; }

        /// <summary>
        /// Add/Update/Delete
        /// </summary>
        public string Action { get; set; }

        public string FieldName { get; set; }

        public string BeforeValue { get; set; }

        public string AfterValue { get; set; }

        public string OperatorId { get; set; }

        public DateTime OperateTime { get; set; }

        public string IPAddress { get; set; }

        public string TraceId { get; set; }

        public string BatchId { get; set; }

        public string TenantId { get; set; }
    }

    /// <summary>
    /// 审计写入器
    /// </summary>
    public interface IAuditWriter
    {
        /// <summary>
        /// 写入审计记录(提交后调用)
        /// </summary>
        Task WriteAsync(IReadOnlyCollection<AuditRecord> records);
    }
}
