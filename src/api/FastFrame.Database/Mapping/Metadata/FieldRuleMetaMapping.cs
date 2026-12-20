using FastFrame.Entity.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FastFrame.Database.Mapping.Metadata
{
    /// <summary>
    /// 字段规则元数据映射(手写，非生成)
    /// </summary>
    public class FieldRuleMetaMapping : BaseEntityMapping<FieldRuleMeta>
    {
        public override void ModelEntityCreating(EntityTypeBuilder<FieldRuleMeta> entityTypeBuilder)
        {
            base.ModelEntityCreating(entityTypeBuilder);

            entityTypeBuilder
                .HasIndex(v => new { v.ModuleName, v.FieldName, v.Tenant_Id })
                .HasDatabaseName("Index_FieldRuleMeta_ModuleName_FieldName_Tenant");
        }
    }
}
