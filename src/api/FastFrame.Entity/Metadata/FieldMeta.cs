using System.ComponentModel.DataAnnotations;

namespace FastFrame.Entity.Metadata
{
    /// <summary>
    /// 字段元数据(覆盖层，只覆盖已有字段的展示属性)
    /// </summary>
    public class FieldMeta : BaseEntity
    {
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
        /// 数据类型
        /// </summary>
        [StringLength(50)]
        public string DataType { get; set; }

        /// <summary>
        /// 控件标识
        /// </summary>
        [StringLength(100)]
        public string Widget { get; set; }

        /// <summary>
        /// 控件参数(JSON)
        /// </summary>
        [StringLength(4000)]
        public string PropsJson { get; set; }

        /// <summary>
        /// 隐藏标记
        /// </summary>
        [StringLength(20)]
        public string Hide { get; set; }

        /// <summary>
        /// 只读标记
        /// </summary>
        [StringLength(20)]
        public string Readonly { get; set; }

        /// <summary>
        /// 是否必填
        /// </summary>
        public bool? IsRequired { get; set; }

        /// <summary>
        /// 排序值
        /// </summary>
        public int? OrderVal { get; set; }

        /// <summary>
        /// 字段说明
        /// </summary>
        [StringLength(500)]
        public string Description { get; set; }

        /// <summary>
        /// 权限标识
        /// </summary>
        [StringLength(100)]
        public string Permission { get; set; }

        /// <summary>
        /// 扩展信息(JSON)
        /// </summary>
        [StringLength(4000)]
        public string ExtJson { get; set; }
    }
}
