using System;
using System.ComponentModel.DataAnnotations;

namespace FastFrame.Entity.Basis
{
    /// <summary>
    /// 业务数据变更审计
    /// </summary>
    public class AuditLog : IEntity, INotGenerateKey
    {
        public string Id { get; set; }

        /// <summary>
        /// 模块名
        /// </summary>
        [StringLength(100)]
        public string ModuleName { get; set; }

        /// <summary>
        /// 单据ID
        /// </summary>
        [StringLength(25)]
        public string Bill_Id { get; set; }

        /// <summary>
        /// 动作(Add/Update/Delete)
        /// </summary>
        [StringLength(20)]
        public string Action { get; set; }

        /// <summary>
        /// 字段名
        /// </summary>
        [StringLength(100)]
        public string FieldName { get; set; }

        /// <summary>
        /// 前值
        /// </summary>
        [StringLength(4000)]
        public string BeforeValue { get; set; }

        /// <summary>
        /// 后值
        /// </summary>
        [StringLength(4000)]
        public string AfterValue { get; set; }

        /// <summary>
        /// 操作人
        /// </summary>
        [StringLength(25)]
        public string Operator_Id { get; set; }

        /// <summary>
        /// 操作时间
        /// </summary>
        public DateTime OperateTime { get; set; }

        /// <summary>
        /// IP地址
        /// </summary>
        [StringLength(50)]
        public string IPAddress { get; set; }

        /// <summary>
        /// 追踪ID
        /// </summary>
        [StringLength(50)]
        public string TraceId { get; set; }

        /// <summary>
        /// 批次ID(同一请求/批量共享)
        /// </summary>
        [StringLength(25)]
        public string Batch_Id { get; set; }

        /// <summary>
        /// 租户ID
        /// </summary>
        [StringLength(25)]
        public string Tenant_Id { get; set; }
    }
}
