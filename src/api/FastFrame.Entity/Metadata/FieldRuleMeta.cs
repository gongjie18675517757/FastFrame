using System.ComponentModel.DataAnnotations;

namespace FastFrame.Entity.Metadata
{
    /// <summary>
    /// 字段校验规则元数据(覆盖层)
    /// </summary>
    public class FieldRuleMeta : BaseEntity
    {
        /// <summary>
        /// 字段元数据ID
        /// </summary>
        public string FieldMeta_Id { get; set; }

        /// <summary>
        /// 模块名
        /// </summary>
        [Required]
        [StringLength(100)]
        public string ModuleName { get; set; }

        /// <summary>
        /// 字段名
        /// </summary>
        [Required]
        [StringLength(100)]
        public string FieldName { get; set; }

        /// <summary>
        /// 规则名
        /// </summary>
        [Required]
        [StringLength(50)]
        public string RuleName { get; set; }

        /// <summary>
        /// 规则参数(JSON)
        /// </summary>
        [StringLength(500)]
        public string RuleParsJson { get; set; }

        /// <summary>
        /// 错误提示
        /// </summary>
        [StringLength(500)]
        public string Message { get; set; }
    }
}
