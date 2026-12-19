using FastFrame.Entity.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FastFrame.Database.Mapping.Metadata
{
    /// <summary>
    /// 模块元数据映射(手写，非生成)
    /// </summary>
    public class ModuleMetaMapping : BaseEntityMapping<ModuleMeta>
    {
        public override void ModelEntityCreating(EntityTypeBuilder<ModuleMeta> entityTypeBuilder)
        {
            base.ModelEntityCreating(entityTypeBuilder);

            entityTypeBuilder
                .HasIndex(v => new { v.ModuleName, v.Tenant_Id })
                .HasDatabaseName("Index_ModuleMeta_ModuleName_Tenant");
        }
    }
}
