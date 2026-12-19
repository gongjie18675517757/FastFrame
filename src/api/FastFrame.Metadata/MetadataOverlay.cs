using System.Collections.Generic;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 元数据覆盖层(全部字段可空，空值不覆盖)
    /// </summary>
    public class MetadataOverlay
    {
        /// <summary>
        /// 模块说明
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// 树结构
        /// </summary>
        public bool? IsTree { get; set; }

        /// <summary>
        /// 是否允许导入
        /// </summary>
        public bool? AllowImport { get; set; }

        /// <summary>
        /// 字段覆盖
        /// </summary>
        public List<FieldOverlay> Fields { get; } = [];

        /// <summary>
        /// 规则覆盖(追加到特性规则之后)
        /// </summary>
        public List<FieldRuleOverlay> Rules { get; } = [];

        /// <summary>
        /// 是否有任何有效覆盖
        /// </summary>
        public bool HasValue => Description != null || IsTree != null || AllowImport != null || Fields.Count > 0 || Rules.Count > 0;
    }

    /// <summary>
    /// 字段覆盖
    /// </summary>
    public class FieldOverlay
    {
        public string FieldName { get; set; }
        public string DataType { get; set; }
        public string Widget { get; set; }
        public string PropsJson { get; set; }
        public string Hide { get; set; }
        public string Readonly { get; set; }
        public bool? IsRequired { get; set; }
        public int? OrderVal { get; set; }
        public string Description { get; set; }
        public string Permission { get; set; }
        public string ExtJson { get; set; }
    }

    /// <summary>
    /// 规则覆盖
    /// </summary>
    public class FieldRuleOverlay
    {
        public string FieldName { get; set; }
        public string RuleName { get; set; }
        public string RuleParsJson { get; set; }
        public string Message { get; set; }
    }
}
