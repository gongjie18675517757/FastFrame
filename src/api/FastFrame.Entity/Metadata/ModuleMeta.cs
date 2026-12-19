using System;
using System.ComponentModel.DataAnnotations;

namespace FastFrame.Entity.Metadata
{
    /// <summary>
    /// 模块元数据(覆盖层)
    /// </summary>
    public class ModuleMeta : BaseEntity
    {
        /// <summary>
        /// 模块名
        /// </summary>
        [Required]
        [StringLength(100)]
        public string ModuleName { get; set; }

        /// <summary>
        /// 说明
        /// </summary>
        [StringLength(500)]
        public string Description { get; set; }

        /// <summary>
        /// 树结构
        /// </summary>
        public bool? IsTree { get; set; }

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool? Enabled { get; set; }

        /// <summary>
        /// 是否允许导入
        /// </summary>
        public bool? AllowImport { get; set; }

        /// <summary>
        /// 版本
        /// </summary>
        [StringLength(50)]
        public string Version { get; set; }
    }
}
